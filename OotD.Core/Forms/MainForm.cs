using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Office.Interop.Outlook;
using Microsoft.Win32;
using NLog;
using OotD.Controls;
using OotD.Enums;
using OotD.Events;
using OotD.Preferences;
using OotD.Properties;
using OotD.Utility;
using Application = System.Windows.Forms.Application;
using Exception = System.Exception;
using View = Microsoft.Office.Interop.Outlook.View;

namespace OotD.Forms;

using static OotD.Forms.MainFormCalendarNavigation;
using static OotD.Forms.MainFormFolderPolicy;
using static OotD.Forms.MainFormToolbarPolicy;
using static OotD.Forms.MainFormViewXmlPolicy;
using static OotD.Forms.MainFormVirtualDesktopPolicy;
using static OotD.Forms.MainFormWindowPolicy;

/// <inheritdoc />
/// <summary>
///     This is the form that hosts the outlook view control. One of these will exist for each instance.
/// </summary>
[ExcludeFromCodeCoverage]
public partial class MainForm : Form, IMessageFilter
{
    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

    // Size of the invisible resize grips just inside the window edges, in logical (96 DPI) pixels.
    private const int ResizeEdgeWidth = 6;
    private const int ResizeCornerLength = 16;

    private readonly StickyWindow _stickyWindow;
    private string? _customFolder;
    private OutlookFolderDefinition _customFolderDefinition;
    private ToolStripMenuItem? _customMenu;

    // To avoid flicker when moving or resizing, this variable is set when a move or resize is started
    // and then reset when the move or resize is done.  SetWindowPos inside of WndProc will not fire
    // when this is true.
    private bool _movingOrResizing;
    private bool _outlookContextMenuActivated;
    private MAPIFolder? _outlookFolder;
    private DateTime _previousDate;

    /// <summary>
    ///     Sets up the form for the current instance.
    /// </summary>
    /// <param name="instanceName">The name of the instance to display.</param>
    public MainForm(string instanceName)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            InitializeComponent();
            _logger.Debug($"{instanceName}: creating the Outlook view control took {stopwatch.ElapsedMilliseconds} ms");

            // The Outlook view control can't render dark, but it partially honours the ambient colours
            // it inherits from its container. Pin them to the light-mode values so it renders as it
            // did before dark mode, rather than as a patchy mix of light and dark (#187).
            ViewControlHostPanel.BackColor = OutlookViewControl.BackColor = Color.FromArgb(240, 240, 240);
            ViewControlHostPanel.ForeColor = OutlookViewControl.ForeColor = Color.Black;

            FitTransparencySliderToHeader();
            HeaderPanel.Resize += (_, _) => FitTransparencySliderToHeader();
        }
        catch (COMException loE)
        {
            _logger.Error("Error initializing main view: {0}", loE);
            if (OutlookStartupDiagnostics.Classify(loE) == OutlookStartupProblem.ClassNotRegistered)
            {
                MessageBox.Show(this, OutlookStartupDiagnostics.GetMessage(loE, NewOutlook.IsEnabled()),
                    Resources.ErrorCaption, MessageBoxButtons.OK, MessageBoxIcon.Error);
                throw;
            }
        }

        try
        {
            ApplyLocalizedMenuText();

            InstanceName = instanceName;
            Preferences = new InstancePreferences(InstanceName);

            // Uniquely identify the previous/next buttons for use in an ugly hack below.
            ButtonNext.Tag = Guid.NewGuid();
            ButtonPrevious.Tag = Guid.NewGuid();

            SuspendLayout();
            LoadSettings();
            ResumeLayout();
            RemoveFromAeroPeek();

            // hook up sticky window instance and events to let us know when resizing/moving
            // has ended so we can update the form dimensions in the preferences.
            _stickyWindow = new StickyWindow(this);
            _stickyWindow.MoveEnded += (_, _) =>
            {
                _movingOrResizing = false;
                SaveFormDimensions();
            };
            _stickyWindow.ResizeEnded += (_, _) =>
            {
                _movingOrResizing = false;
                SaveFormDimensions();
            };

            // hook up event to keep the date in the header bar up to date
            OutlookViewControl.SelectionChange += OnAxOutlookViewControlOnSelectionChange;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error initializing window.");
            MessageBox.Show(this, OutlookStartupDiagnostics.GetMessage(ex, NewOutlook.IsEnabled()),
                Resources.ErrorCaption, MessageBoxButtons.OK, MessageBoxIcon.Error);
            throw;
        }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;

            // Only apply WS_EX_TOOLWINDOW (hide from Alt+Tab) if NOT assigned to a specific virtual desktop.
            // Tool windows don't properly respect virtual desktop assignments in Windows,
            // so we need to use a regular window style when virtual desktop pinning is desired.
            if (ShouldHideFromAltTab(Preferences?.VirtualDesktopId))
            {
                cp.ExStyle |= 0x80; // Turn on WS_EX_TOOLWINDOW style bit to hide window from alt-tab
            }

            return cp;
        }
    }

    private void OnAxOutlookViewControlOnSelectionChange(object? sender, EventArgs args)
    {
        try
        {
            LabelCurrentDate.Text = OutlookViewControl.SelectedDate.ToLongDateString();
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Error setting date in header.");
        }
    }

    private void RemoveFromAeroPeek()
    {
        UnsafeNativeMethods.RemoveWindowFromAeroPeek(this);
    }

    /// <summary>
    ///     Get the location of the Select folder menu in the tray context menu.
    /// </summary>
    /// <returns></returns>
    private int GetSelectFolderMenuLocation()
    {
        return TrayMenu.Items.IndexOf(SelectFolderMenu);
    }

    /// <summary>
    ///     Loads user preferences from registry and applies them.
    /// </summary>
    private void LoadSettings()
    {
        // There should be no reason other than first run as to why the Store and Entry IDs are 
        // empty. 
        if (string.IsNullOrEmpty(Preferences.OutlookFolderStoreId))
        {
            ResetFolderToDefaultCalendar();
        }

        TimeStartupStep("opening the saved folder", OpenSavedFolder);

        TimeStartupStep("looking up the folder", SetMAPIFolder);

        SetWindowOpacity();

        SetInitialPosition();

        SetSelectedMenuItem();

        TimeStartupStep("applying the saved view", InitializeViewsFromPreferences);

        // Get a copy of the possible outlook views for the selected folder and populate the context menu for this instance. 
        TimeStartupStep("listing the folder's views", UpdateOutlookViewsList);

        // Sets whether the instance is allowed to be edited or not
        if (Preferences.DisableEditing)
        {
            DisableEnableEditing();
        }

        // Apply virtual desktop assignment if configured
        ApplyVirtualDesktopAssignment();
    }

    private void OpenSavedFolder()
    {
        // The saved folder may no longer exist (e.g. its account was removed or Outlook's views were reset
        // with /cleanviews). Fall back to the default calendar rather than failing to load the instance.
        try
        {
            OutlookViewControl.Folder = Preferences.OutlookFolderName;
        }
        catch (COMException ex)
        {
            _logger.Warn(ex,
                $"Could not open saved folder '{Preferences.OutlookFolderName}', falling back to the default calendar.");
            ResetFolderToDefaultCalendar();
            Preferences.OutlookFolderView = string.Empty;
            Preferences.ViewXml = string.Empty;
            OutlookViewControl.Folder = Preferences.OutlookFolderName;
        }
    }

    /// <summary>
    ///     Runs one step of loading this instance and logs how long it took, to help diagnose slow startups.
    /// </summary>
    private void TimeStartupStep(string description, System.Action step)
    {
        var stopwatch = Stopwatch.StartNew();
        step();
        _logger.Debug($"{InstanceName}: {description} took {stopwatch.ElapsedMilliseconds} ms");
    }

    /// <summary>
    ///     Applies the saved virtual desktop assignment to this window.
    /// </summary>
    private void ApplyVirtualDesktopAssignment()
    {
        if (!VirtualDesktopManager.IsVirtualDesktopSupported)
        {
            _logger.Debug("Virtual Desktop features not supported on this system");
            return;
        }

        try
        {
            var desktopId = GetAssignedVirtualDesktopId(Preferences.VirtualDesktopId);
            if (!desktopId.HasValue)
            {
                _logger.Debug("No virtual desktop assignment for this instance");
                return;
            }

            _logger.Info($"Applying virtual desktop assignment: {desktopId}");

            if (VirtualDesktopManager.MoveWindowToDesktop(Handle, desktopId.Value))
            {
                _logger.Info($"Successfully moved instance '{InstanceName}' to virtual desktop {desktopId}");
            }
            else
            {
                _logger.Warn($"Failed to move instance '{InstanceName}' to virtual desktop {desktopId}. The desktop may no longer exist.");
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to apply virtual desktop assignment");
        }
    }



    private void ResetFolderToDefaultCalendar()
    {
        var calendar = GetFolderFromViewType(FolderViewType.Calendar);
        Preferences.OutlookFolderName = nameof(FolderViewType.Calendar);
        Preferences.OutlookFolderStoreId = calendar?.StoreID;
        Preferences.OutlookFolderEntryId = calendar?.EntryID;
    }

    private void InitializeViewsFromPreferences()
    {
        // The view control's folder was already applied (and validated) at the start of LoadSettings.

        // Sets the selected view from preferences.
        try
        {
            if (!string.IsNullOrEmpty(Preferences.OutlookFolderView))
            {
                OutlookViewControl.View = Preferences.OutlookFolderView;
            }
        }
        catch
        {
            // if we get an exception here, it means the view stored doesn't apply to the current folder view,
            // so just reset it.
            Preferences.OutlookFolderView = string.Empty;
        }

        if (!string.IsNullOrEmpty(Preferences.ViewXml))
        {
            SetViewXMLForType();
        }
        else
        {
            SetViewXml(GetDefaultViewXmlForFolder(Preferences.OutlookFolderName,
                GetFolderFromViewType(FolderViewType.Calendar)?.Name, Resources.MonthXML));
        }
    }

    private void SetViewXMLForType()
    {
        if (ShouldPersistViewXmlForFolder(Preferences.OutlookFolderName,
                GetFolderFromViewType(FolderViewType.Calendar)?.Name))
        {
            SetViewXml(Preferences.ViewXml!);
        }
        else
        {
            OutlookViewControl.ViewXML = string.Empty;

            if (!string.IsNullOrEmpty(Preferences.OutlookFolderView))
            {
                try
                {
                    OutlookViewControl.View = Preferences.OutlookFolderView;
                }
                catch
                {
                    Preferences.OutlookFolderView = string.Empty;
                }
            }
        }
    }




    private void SetSelectedMenuItem()
    {
        var knownFolderNames = DefaultFolderViewTypes.ToDictionary(
            type => type,
            type => GetFolderFromViewType(type)?.Name);

        switch (MatchFolderViewTypeByName(Preferences.OutlookFolderName, knownFolderNames))
        {
            case FolderViewType.Calendar:
                CalendarMenu.Checked = true;
                break;
            case FolderViewType.Contacts:
                ContactsMenu.Checked = true;
                break;
            case FolderViewType.Inbox:
                InboxMenu.Checked = true;
                break;
            case FolderViewType.Notes:
                NotesMenu.Checked = true;
                break;
            case FolderViewType.Tasks:
                TasksMenu.Checked = true;
                break;
            case FolderViewType.Todo:
                TodosMenu.Checked = true;
                break;
            default:
                SelectCustomFolder();
                break;
        }
    }



    private void SelectCustomFolder()
    {
        _customFolder = Preferences.OutlookFolderName;
        var folderName = GetFolderNameFromFullPath(_customFolder);
        TrayMenu.Items.Insert(GetSelectFolderMenuLocation() + 1,
            new ToolStripMenuItem(folderName, null, CustomFolderMenu_Click));
        _customMenu = (ToolStripMenuItem)TrayMenu.Items[GetSelectFolderMenuLocation() + 1];
        _customMenu?.Checked = true;

        // store the custom folder definition in case the user wants to switch back to it and we need to reload it.
        _customFolderDefinition.OutlookFolderName = Preferences.OutlookFolderName;
        _customFolderDefinition.OutlookFolderStoreId = Preferences.OutlookFolderStoreId;
        _customFolderDefinition.OutlookFolderEntryId = Preferences.OutlookFolderEntryId;
    }

    private void SetInitialPosition()
    {
        try
        {
            var savedBounds = new Rectangle(Preferences.Left, Preferences.Top, Preferences.Width, Preferences.Height);
            var screenAreas = Screen.AllScreens.Select(s => s.WorkingArea).ToArray();
            var isOnScreen = IsWindowOnAnyScreen(savedBounds, screenAreas);

            if (isOnScreen)
            {
                Left = Preferences.Left;
                Top = Preferences.Top;
                Width = Preferences.Width;
                Height = Preferences.Height;
            }
            else
            {
                IsAtFallbackPosition = true;
                Left = InstancePreferences.DefaultLeftPosition;
                Top = InstancePreferences.DefaultTopPosition;
                Width = Preferences.Width;
                Height = Preferences.Height;
            }
        }
        catch (Exception ex)
        {
            Left = InstancePreferences.DefaultLeftPosition;
            Top = InstancePreferences.DefaultTopPosition;
            Width = InstancePreferences.DefaultWidth;
            Height = InstancePreferences.DefaultHeight;
            _logger.Error(ex, "Error setting window position.");
            MessageBox.Show(this, Resources.ErrorSettingDimensions, Resources.ErrorCaption, MessageBoxButtons.OK,
                MessageBoxIcon.Error, MessageBoxDefaultButton.Button1);
        }
    }

    private void SetWindowOpacity()
    {
        try
        {
            Opacity = Preferences.Opacity;
        }
        catch (Exception ex)
        {
            // use default if there was a problem
            Opacity = InstancePreferences.DefaultOpacity;
            _logger.Error(ex, "Error setting opacity.");
            MessageBox.Show(this, Resources.ErrorSettingOpacity, Resources.ErrorCaption, MessageBoxButtons.OK,
                MessageBoxIcon.Error, MessageBoxDefaultButton.Button1);
        }

        TransparencySlider.Value = (int)(Preferences.Opacity * 100);
        TransparencyMenuSlider.Value = (int)(Preferences.Opacity * 100);
        OpacityLabel.Text = Resources.Opacity + Math.Round(Preferences.Opacity * 100) + Resources.Percentage;
    }

    /// <summary>
    ///     This will populate the _outlookFolder object with the MapiFolder for the EntryID and StoreId stored
    ///     in the registry.
    /// </summary>
    private void SetMAPIFolder()
    {
        // Load up the MAPI Folder from Entry / Store IDs 
        if (!string.IsNullOrEmpty(Preferences.OutlookFolderEntryId) &&
            !string.IsNullOrEmpty(Preferences.OutlookFolderStoreId))
        {
            try
            {
                _outlookFolder = Startup.OutlookNameSpace?.GetFolderFromID(Preferences.OutlookFolderEntryId,
                    Preferences.OutlookFolderStoreId);
                if (_outlookFolder != null)
                {
                    ShowToolbarButtonsFor(_outlookFolder.DefaultMessageClass);
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error setting MAPI folder.");
            }
        }
        else
        {
            _outlookFolder = null;
        }
    }

    /// <summary>
    ///     This will populate a dropdown off the instance context menu with the available
    ///     views in outlook, it will also associate the MenuItem with the event handler.
    /// </summary>
    private void UpdateOutlookViewsList()
    {
        OutlookViewsMenu.DropDownItems.Clear();
        OutlookFolderViews = [];

        if (_outlookFolder == null)
        {
            return;
        }

        foreach (var view in _outlookFolder.Views)
        {
            var typedView = (View)view!;
            var viewItem = new ToolStripMenuItem(typedView.Name) { Tag = view };

            viewItem.Click += ViewItem_Click;

            if (typedView.Name == Preferences.OutlookFolderView)
            {
                viewItem.Checked = true;
            }

            OutlookViewsMenu.DropDownItems.Add(viewItem);

            OutlookFolderViews.Add(typedView);
        }
    }

    /// <summary>
    ///     Will select the passed menu item in the views dropdown list.
    /// </summary>
    /// <param name="viewItem">ToolStripMenuItem that is to be checked.</param>
    private void CheckSelectedView(ToolStripMenuItem viewItem)
    {
        CheckSelectedMenuItemInCollection(viewItem, OutlookViewsMenu.DropDownItems);
    }


    /// <summary>
    /// </summary>
    /// <param name="oFolder"></param>
    /// <returns></returns>
    private static string GenerateFolderPathFromObject(MAPIFolder? oFolder)
    {
        var fullFolderPath = "\\\\";
        if (oFolder != null)
        {
            var subfolders = new List<string> { oFolder.Name };

            while (oFolder?.Parent != null)
            {
                oFolder = oFolder.Parent as MAPIFolder;
                if (oFolder != null)
                {
                    subfolders.Add(oFolder.Name);
                }
            }

            for (var i = subfolders.Count - 1; i >= 0; i--)
            {
                fullFolderPath += subfolders[i] + "\\";
            }
        }

        if (fullFolderPath.EndsWith('\\'))
        {
            fullFolderPath = fullFolderPath[..^1];
        }

        return fullFolderPath;
    }


    private void ShowHideDesktopComponent()
    {
        Visible = !Visible;
        HideShowMenu.Text = Visible ? Resources.Hide : Resources.Show;
    }


    private void DisableEnableEditing()
    {
        var disable = OutlookViewControl.Enabled;
        DisableEnableEditingMenu.Checked = disable;
        Preferences.DisableEditing = disable;
        OutlookViewControl.Enabled = !disable;
    }



    /// <summary>
    ///     Returns a MAPI Folder for the passes FolderViewType.
    /// </summary>
    /// <param name="folderViewType"></param>
    /// <returns></returns>
    private static MAPIFolder? GetFolderFromViewType(FolderViewType folderViewType)
    {
        return folderViewType switch
        {
            FolderViewType.Inbox => Startup.OutlookNameSpace?.GetDefaultFolder(OlDefaultFolders.olFolderInbox),
            FolderViewType.Calendar => Startup.OutlookNameSpace?.GetDefaultFolder(OlDefaultFolders.olFolderCalendar),
            FolderViewType.Contacts => Startup.OutlookNameSpace?.GetDefaultFolder(OlDefaultFolders.olFolderContacts),
            FolderViewType.Notes => Startup.OutlookNameSpace?.GetDefaultFolder(OlDefaultFolders.olFolderNotes),
            FolderViewType.Tasks => Startup.OutlookNameSpace?.GetDefaultFolder(OlDefaultFolders.olFolderTasks),
            FolderViewType.Todo => Startup.OutlookNameSpace?.GetDefaultFolder(OlDefaultFolders.olFolderToDo),
            _ => null
        };
    }

    /// <summary>
    ///     Checks the passed in menu item and deselects the rest.
    ///     This is used only for the folder types menu.
    /// </summary>
    /// <param name="itemToCheck"></param>
    private void CheckSelectedMenuItem(ToolStripMenuItem? itemToCheck)
    {
        var menuItems = new List<ToolStripMenuItem>
        {
            CalendarMenu,
            ContactsMenu,
            InboxMenu,
            NotesMenu,
            TasksMenu,
            TodosMenu
        };

        if (_customMenu != null)
        {
            menuItems.Add(_customMenu);
        }

        CheckSelectedMenuItemInCollection(itemToCheck, menuItems);
    }

    /// <summary>
    ///     For a given collection of MenuItems this function will iterate through them and then check the passed item.
    /// </summary>
    /// <param name="itemToCheck">Item to check in the list</param>
    /// <param name="menuItems">List of the menuItems to check</param>
    private static void CheckSelectedMenuItemInCollection(ToolStripMenuItem? itemToCheck, IEnumerable menuItems)
    {
        foreach (var menuItem in menuItems)
        {
            if (menuItem != null)
            {
                ((ToolStripMenuItem)menuItem).Checked = menuItem == itemToCheck;
            }
        }
    }

    /// <summary>
    ///     Generic function to deal with menu check items for selecting the folders to view.
    /// </summary>
    /// <param name="folderViewType"></param>
    /// <param name="itemToCheck"></param>
    private void DefaultFolderTypesClicked(FolderViewType folderViewType, ToolStripMenuItem itemToCheck)
    {
        if (ShouldClearViewXmlForFolderType(folderViewType))
        {
            SetViewXml(string.Empty);
        }

        try
        {
            OutlookViewControl.Folder = GetFolderFromViewType(folderViewType)?.Name;

            Preferences.OutlookFolderName = GetFolderFromViewType(folderViewType)?.Name;
            Preferences.OutlookFolderStoreId = GetFolderFromViewType(folderViewType)?.StoreID;
            Preferences.OutlookFolderEntryId = GetFolderFromViewType(folderViewType)?.EntryID;

            SetMAPIFolder();

            UpdateOutlookViewsList();

            CheckSelectedMenuItem(itemToCheck);
        }
        catch (Exception ex)
        {
            MessageBox.Show(Resources.ViewTypeNotSupported, Resources.ErrorCaption, MessageBoxButtons.OK);
            _logger.Error(ex, "Unable to set Outlook folder.");
        }
    }

    /// <summary>
    ///     Given a defaultMessagePath, show the appropriate buttons in the toolbar for that view.
    /// </summary>
    /// <param name="defaultMessagePath"></param>
    private void ShowToolbarButtonsFor(string defaultMessagePath)
    {
        _logger.Info($"Outlook folder path: {defaultMessagePath}");
        var toolbarState = GetToolbarButtonVisibilityFor(defaultMessagePath);

        TodayButton.Visible = toolbarState.CalendarNavigationVisible;
        DayButton.Visible = toolbarState.CalendarNavigationVisible;
        WeekButton.Visible = toolbarState.CalendarNavigationVisible;
        WorkWeekButton.Visible = toolbarState.CalendarNavigationVisible;
        MonthButton.Visible = toolbarState.CalendarNavigationVisible;
        ButtonPrevious.Visible = toolbarState.CalendarNavigationVisible;
        ButtonNext.Visible = toolbarState.CalendarNavigationVisible;
        LabelCurrentDate.Visible = toolbarState.CalendarNavigationVisible;

        if (toolbarState.NewEmailButtonVisible)
        {
            NewEmailButton.Left = ButtonNext.Left;
        }

        NewEmailButton.Visible = toolbarState.NewEmailButtonVisible;
    }


    private void UpdateCustomFolder(MAPIFolder? oFolder)
    {
        if (oFolder == null)
        {
            return;
        }

        try
        {
            // Remove old item (SelectMenu+1)
            if (_customMenu != null && TrayMenu.Items.Contains(_customMenu))
            {
                TrayMenu.Items.Remove(_customMenu);
            }

            var folderPath = GetFolderPath(GenerateFolderPathFromObject(oFolder));
            OutlookViewControl.Folder = folderPath;

            // Save the EntryId and the StoreId for this folder in the preferences. 
            Preferences.OutlookFolderEntryId = oFolder.EntryID;
            Preferences.OutlookFolderStoreId = oFolder.StoreID;
            Preferences.OutlookFolderName = folderPath;

            // store the custom folder details in memory as well, in case the user wants to switch back to it.
            _customFolderDefinition.OutlookFolderName = Preferences.OutlookFolderName;
            _customFolderDefinition.OutlookFolderStoreId = Preferences.OutlookFolderStoreId;
            _customFolderDefinition.OutlookFolderEntryId = Preferences.OutlookFolderEntryId;

            _customFolder = Preferences.OutlookFolderName;

            // Update the UI to reflect the new settings. 
            TrayMenu.Items.Insert(GetSelectFolderMenuLocation() + 1,
                new ToolStripMenuItem(oFolder.Name, null, CustomFolderMenu_Click));
            _customMenu = (ToolStripMenuItem)TrayMenu.Items[GetSelectFolderMenuLocation() + 1];

            SetMAPIFolder();
            CheckSelectedMenuItem(_customMenu);
            UpdateOutlookViewsList();
        }
        catch (Exception)
        {
            MessageBox.Show(this, Resources.ErrorSettingFolder, Resources.ErrorCaption, MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void ResizeForm(ResizeDirection direction)
    {
        if (GlobalPreferences.LockPosition)
        {
            return;
        }

        _movingOrResizing = true;

        var dir = direction switch
        {
            ResizeDirection.Left => UnsafeNativeMethods.HT.HTLEFT,
            ResizeDirection.TopLeft => UnsafeNativeMethods.HT.HTTOPLEFT,
            ResizeDirection.Top => UnsafeNativeMethods.HT.HTTOP,
            ResizeDirection.TopRight => UnsafeNativeMethods.HT.HTTOPRIGHT,
            ResizeDirection.Right => UnsafeNativeMethods.HT.HTRIGHT,
            ResizeDirection.BottomRight => UnsafeNativeMethods.HT.HTBOTTOMRIGHT,
            ResizeDirection.Bottom => UnsafeNativeMethods.HT.HTBOTTOM,
            ResizeDirection.BottomLeft => UnsafeNativeMethods.HT.HTBOTTOMLEFT,
            _ => -1
        };

        if (dir == -1)
        {
            return;
        }

        UnsafeNativeMethods.ReleaseCapture();
        UnsafeNativeMethods.SendMessage(Handle, UnsafeNativeMethods.WM.WM_NCLBUTTONDOWN, dir, nint.Zero);
    }

    private void MoveForm()
    {
        if (GlobalPreferences.LockPosition)
        {
            return;
        }

        _movingOrResizing = true;

        UnsafeNativeMethods.ReleaseCapture();
        UnsafeNativeMethods.SendMessage(Handle, UnsafeNativeMethods.WM.WM_NCLBUTTONDOWN,
            UnsafeNativeMethods.HT.HTCAPTION, nint.Zero);
    }

    /// <summary>
    ///     Standard windows message handler.  The main reason this exists is to ensure
    ///     the OotD window always stays behind other windows.  A side effect of that is that even
    ///     context menus from OotD show up behind the main window, so we have to do some trickery below
    ///     to handle that case and make sure that the outlook view control context menu shows up in front of
    ///     the main window.  Since we don't have access to the context menu directly, we have to bring the
    ///     window to the front temporarily while the context menu is visible.  Terrible hack.
    /// </summary>
    /// <param name="m"></param>
    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case UnsafeNativeMethods.WM_PARENTNOTIFY:

                switch (m.WParam.ToInt32())
                {
                    // If we right click on a window, we're bringing up the outlook context menu and
                    // have to temporarily set the window to top most so the context menu is visible.
                    case UnsafeNativeMethods.WM_RBUTTONDOWN:
                        _outlookContextMenuActivated = true;
                        UnsafeNativeMethods.SendWindowToTop(this);
                        WindowMessageTimer.Start();
                        m.Result = nint.Zero;
                        break;
                }

                break;

            case UnsafeNativeMethods.WM_WINDOWPOSCHANGING
                when !_outlookContextMenuActivated &&
                     !Startup.UpdateDetected &&
                     !_movingOrResizing:

                var mwp = Marshal.PtrToStructure<UnsafeNativeMethods.WINDOWPOS>(m.LParam);
                mwp.flags |= UnsafeNativeMethods.SWP_NOZORDER;
                Marshal.StructureToPtr(mwp, m.LParam, true);
                UnsafeNativeMethods.SendWindowToBack(this);
                m.Result = nint.Zero;
                break;

            // Child controls defer WM_SETCURSOR to their parent first; claim it inside the resize grips.
            case UnsafeNativeMethods.WM_SETCURSOR
                when GetResizeDirectionAtCursor() is var direction and not ResizeDirection.None:

                Cursor.Current = GetCursorForResizeDirection(direction);
                m.Result = 1;
                return;
        }

        base.WndProc(ref m);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Application.AddMessageFilter(this);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        Application.RemoveMessageFilter(this);
        base.OnHandleDestroyed(e);
    }

    /// <summary>
    ///     The window has no visible border, so the resize grips sit just inside its edges, on top of the
    ///     header and the Outlook view control. Those child windows get the mouse messages, so intercept
    ///     them here and turn presses near an edge into a resize.
    /// </summary>
    bool IMessageFilter.PreFilterMessage(ref Message m)
    {
        if (m.Msg is not (UnsafeNativeMethods.WM.WM_MOUSEMOVE or UnsafeNativeMethods.WM_LBUTTONDOWN)
            || m.HWnd == Handle
            || !UnsafeNativeMethods.IsChild(Handle, m.HWnd))
        {
            return false;
        }

        var direction = GetResizeDirectionAtCursor();
        if (direction == ResizeDirection.None)
        {
            return false;
        }

        if (m.Msg == UnsafeNativeMethods.WM.WM_MOUSEMOVE)
        {
            Cursor.Current = GetCursorForResizeDirection(direction);
            return true;
        }

        // temporarily hide Outlook View Control because it makes resizing really slow
        ViewControlHostPanel.Visible = false;
        ResizeForm(direction);
        return true;
    }

    private ResizeDirection GetResizeDirectionAtCursor()
    {
        if (!IsHandleCreated || WindowState == FormWindowState.Maximized)
        {
            return ResizeDirection.None;
        }

        return GetResizeDirection(PointToClient(Cursor.Position), Size, GlobalPreferences.LockPosition,
            LogicalToDeviceUnits(ResizeEdgeWidth), LogicalToDeviceUnits(ResizeCornerLength));
    }


    #region Events

#pragma warning disable IDE1006 // Naming Styles
    public EventHandler<InstanceRemovedEventArgs>? InstanceRemoved;

    public EventHandler<InstanceRenamedEventArgs>? InstanceRenamed;
#pragma warning restore IDE1006 // Naming Styles

    private void OnInstanceRemoved(object sender, InstanceRemovedEventArgs e)
    {
        InstanceRemoved?.Invoke(sender, e);
    }

    private void OnInstanceRenamed(object sender, InstanceRenamedEventArgs e)
    {
        InstanceRenamed?.Invoke(sender, e);
    }

    #endregion

    #region Event Handlers

    /// <summary>
    ///     When a view is selected this will change the view control view to it, save it in the
    ///     preferences and then check the box next to the view in the drop down list.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void ViewItem_Click(object? sender, EventArgs e)
    {
        var viewItem = sender as ToolStripMenuItem;

        if (viewItem?.Tag is View view)
        {
            OutlookViewControl.View = view.Name;

            Preferences.OutlookFolderView = view.Name;
        }

        if (viewItem != null)
        {
            CheckSelectedView(viewItem);
        }
    }

    /// <summary>
    ///     This handler will select a custom folder.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void SelectFolderMenu_Click(object? sender, EventArgs e)
    {
        PickCustomFolder();
    }

    /// <summary>
    ///     Lets the user pick any Outlook folder for this instance, as Select Folder in the tray menu does.
    /// </summary>
    internal void PickCustomFolder()
    {
        var oFolder = Startup.OutlookNameSpace?.PickFolder();
        if (oFolder != null)
        {
            UpdateCustomFolder(oFolder);
        }
    }

    /// <summary>
    ///     Switches this instance to one of Outlook's default folders, as picking it from the tray menu does.
    /// </summary>
    internal void ShowDefaultFolder(FolderViewType folderViewType)
    {
        var menuItem = folderViewType switch
        {
            FolderViewType.Calendar => CalendarMenu,
            FolderViewType.Contacts => ContactsMenu,
            FolderViewType.Inbox => InboxMenu,
            FolderViewType.Notes => NotesMenu,
            FolderViewType.Tasks => TasksMenu,
            FolderViewType.Todo => TodosMenu,
            _ => throw new ArgumentOutOfRangeException(nameof(folderViewType), folderViewType, null)
        };

        DefaultFolderTypesClicked(folderViewType, menuItem);
    }

    private void CustomFolderMenu_Click(object? sender, EventArgs e)
    {
        OutlookViewControl.Folder = _customFolder;
        CheckSelectedMenuItem(_customMenu);

        Preferences.OutlookFolderName = _customFolderDefinition.OutlookFolderName;
        Preferences.OutlookFolderStoreId = _customFolderDefinition.OutlookFolderStoreId;
        Preferences.OutlookFolderEntryId = _customFolderDefinition.OutlookFolderEntryId;

        SetMAPIFolder();
    }

    private void CalendarMenu_Click(object? sender, EventArgs e)
    {
        DefaultFolderTypesClicked(FolderViewType.Calendar, CalendarMenu);
    }

    private void ContactsMenu_Click(object? sender, EventArgs e)
    {
        DefaultFolderTypesClicked(FolderViewType.Contacts, ContactsMenu);
    }

    private void InboxMenu_Click(object? sender, EventArgs e)
    {
        DefaultFolderTypesClicked(FolderViewType.Inbox, InboxMenu);
    }

    private void NotesMenu_Click(object sender, EventArgs e)
    {
        DefaultFolderTypesClicked(FolderViewType.Notes, NotesMenu);
    }

    private void TasksMenu_Click(object sender, EventArgs e)
    {
        DefaultFolderTypesClicked(FolderViewType.Tasks, TasksMenu);
    }

    private void ToDosMenu_Click(object sender, EventArgs e)
    {
        DefaultFolderTypesClicked(FolderViewType.Todo, TodosMenu);
    }

    private void HideMenu_Click(object? sender, EventArgs e)
    {
        ShowHideDesktopComponent();
    }

    private void DisableEnableEditingMenu_Click(object? sender, EventArgs e)
    {
        DisableEnableEditing();
    }

    private void RemoveInstanceMenu_Click(object? sender, EventArgs e)
    {
        var result = MessageBox.Show(Parent, Resources.RemoveInstanceConfirmation,
            Resources.ConfirmationCaption, MessageBoxButtons.YesNo,
            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (result != DialogResult.Yes)
        {
            return;
        }

        using (var appReg = Registry.CurrentUser.CreateSubKey(PreferencesRegistry.RootPath))
        {
            appReg.DeleteSubKeyTree(InstanceName);
        }

        OnInstanceRemoved(this, new InstanceRemovedEventArgs(InstanceName));
        Dispose();
    }

    private void UpdateTimer_Tick(object? sender, EventArgs e)
    {
        // increment day in outlook's calendar if we've crossed over into a new day
        if (DateTime.Now.Day != _previousDate.Day)
        {
            try
            {
                OutlookViewControl.GoToToday();
            }
            catch (Exception ex)
            {
                // no big deal if we can't set the day, just ignore and go on.
                _logger.Warn(ex, "Unable to go to today on calendar.");
            }
        }

        _previousDate = DateTime.Now;
    }

    private void SaveFormDimensions()
    {
        Preferences.Left = Left;
        Preferences.Top = Top;
        Preferences.Width = Width;
        Preferences.Height = Height;
    }

    private void ExitMenu_Click(object sender, EventArgs e)
    {
        // persist the latest view state, matching the InstanceManager exit path.
        SaveCurrentViewSettings();

        Dispose();
        Startup.DisposeOutlookObjects();

        Application.Exit();
    }

    private void RenameInstanceMenu_Click(object sender, EventArgs e)
    {
        var title = Resources.ResourceManager.GetString("RenameInstance")!;
        var otherInstanceNames = PreferencesRegistry.GetSubKeyNames()
            .Where(name => !string.Equals(name, InstanceName, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var result = InputBox.Show(this, "", title, InstanceName,
            InstanceManagerTrayPolicy.CreateInstanceNameValidator(otherInstanceNames));
        if (!result.Ok || result.Text == InstanceName)
        {
            return;
        }

        using var parentKey = Registry.CurrentUser.OpenSubKey(PreferencesRegistry.RootPath, true);
        if (parentKey == null)
        {
            return;
        }

        RegistryHelper.RenameSubKey(parentKey, InstanceName, result.Text);
        var oldInstanceName = InstanceName;
        InstanceName = result.Text;
        Preferences.Dispose();
        Preferences = new InstancePreferences(InstanceName);

        OnInstanceRenamed(this, new InstanceRenamedEventArgs(oldInstanceName, InstanceName));
    }

    private void MainForm_MouseDown(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || WindowState == FormWindowState.Maximized)
        {
            return;
        }

        // temporarily hide Outlook View Control because it makes resizing really slow
        ViewControlHostPanel.Visible = false;
        ResizeForm(ResizeDir);
    }

    private void MainForm_MouseUp(object sender, MouseEventArgs e)
    {
        // restore Outlook View Control visibly
        ViewControlHostPanel.Visible = true;
    }

    private void MainForm_MouseMove(object sender, MouseEventArgs e)
    {
        ResizeDir = GetResizeDirectionAtCursor();
    }


    private void HeaderPanel_MouseDown(object sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && WindowState != FormWindowState.Maximized)
        {
            MoveForm();
        }
    }

    private void LabelBackground_MouseDown(object sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && WindowState != FormWindowState.Maximized)
        {
            MoveForm();
        }
    }

    private void LabelCurrentDate_MouseDown(object sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && WindowState != FormWindowState.Maximized)
        {
            MoveForm();
        }
    }

    #region Resize Cursor Reset Events

    private void HeaderPanel_MouseMove(object sender, MouseEventArgs e)
    {
        ResizeDir = ResizeDirection.None;
        Cursor = Cursors.SizeAll;
    }

    private void WorkWeekButton_MouseHover(object sender, EventArgs e)
    {
        ResizeDir = ResizeDirection.None;
        Cursor = Cursors.Default;
    }

    private void DayButton_MouseHover(object sender, EventArgs e)
    {
        ResizeDir = ResizeDirection.None;
        Cursor = Cursors.Default;
    }

    private void TodayButton_MouseHover(object sender, EventArgs e)
    {
        ResizeDir = ResizeDirection.None;
        Cursor = Cursors.Default;
    }

    private void WeekButton_MouseHover(object sender, EventArgs e)
    {
        ResizeDir = ResizeDirection.None;
        Cursor = Cursors.Default;
    }

    private void MonthButton_MouseHover(object sender, EventArgs e)
    {
        ResizeDir = ResizeDirection.None;
        Cursor = Cursors.Default;
    }

    private void ButtonPrevious_MouseHover(object sender, EventArgs e)
    {
        ResizeDir = ResizeDirection.None;
        Cursor = Cursors.Default;
    }

    private void ButtonNext_MouseHover(object sender, EventArgs e)
    {
        ResizeDir = ResizeDirection.None;
        Cursor = Cursors.Default;
    }

    private void TransparencySlider_MouseHover(object sender, EventArgs e)
    {
        ResizeDir = ResizeDirection.None;
        Cursor = Cursors.Default;
    }

    /// <summary>
    ///     The trackbar sizes its thumb and padding in raw pixels, so at 100% scaling it ends up taller
    ///     than the header and the thumb gets clipped. Shrink the thumb to fit and centre it vertically.
    /// </summary>
    private void FitTransparencySliderToHeader()
    {
        const int defaultThumbSize = 16;
        var headerHeight = HeaderPanel.ClientSize.Height;
        var thumbSize = Math.Max(1, Math.Min(defaultThumbSize, headerHeight - LogicalToDeviceUnits(4)));

        TransparencySlider.IndentHeight = 0;
        TransparencySlider.TrackerSize = new Size(thumbSize, thumbSize);
        TransparencySlider.Top = (headerHeight - TransparencySlider.Height) / 2;
    }

    private void NewEmailButton_MouseHover(object sender, EventArgs e)
    {
        ResizeDir = ResizeDirection.None;
        Cursor = Cursors.Default;
    }

    private void LabelCurrentDate_MouseHover(object sender, EventArgs e)
    {
        Cursor = Cursors.SizeAll;
    }

    private void LabelBackground_MouseHover(object sender, EventArgs e)
    {
        Cursor = Cursors.SizeAll;
    }

    #endregion

    public void SaveCurrentViewSettings()
    {
        var settings = GetSavedViewSettings(OutlookViewControl.View, OutlookViewControl.Folder,
            OutlookViewControl.ViewXML, GetFolderFromViewType(FolderViewType.Calendar)?.Name);

        Preferences.OutlookFolderView = settings.OutlookFolderView;
        Preferences.OutlookFolderName = settings.OutlookFolderName;
        SetViewXml(settings.ViewXml);
    }


    private void SetViewXml(string value)
    {
        value = ApplyOutlookTimeScale(value, GetOutlookCalendarViewXml());
        OutlookViewControl.ViewXML = value;
        Preferences.ViewXml = value;
    }

    /// <summary>
    ///     Returns the XML of the view the user has selected for the calendar in Outlook itself, so settings made
    ///     there (such as the time scale) can be carried over to OotD's calendar views.
    /// </summary>
    private static string? GetOutlookCalendarViewXml()
    {
        try
        {
            return (GetFolderFromViewType(FolderViewType.Calendar)?.CurrentView as View)?.XML;
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Could not read Outlook's calendar view XML.");
            return null;
        }
    }

    private void DayButton_Click(object sender, EventArgs e)
    {
        SetViewXml(Resources.DayXML);
    }

    private void WorkWeekButton_Click(object sender, EventArgs e)
    {
        SetViewXml(Resources.WorkWeekXML);
    }

    private void WeekButton_Click(object sender, EventArgs e)
    {
        SetViewXml(Resources.WeekXML);
    }

    private void MonthButton_Click(object sender, EventArgs e)
    {
        SetViewXml(Resources.MonthXML);
    }

    private void TodayButton_Click(object sender, EventArgs e)
    {
        OutlookViewControl.GoToToday();
    }

    private void NewEmailButton_Click(object sender, EventArgs e)
    {
        OutlookViewControl.NewMessage();
    }

    private void ButtonPrevious_Click(object sender, EventArgs e)
    {
        // get the view mode from the current ViewXML, this will tell us what calendar view we're in
        var mode = GetCurrentCalendarViewMode();

        SetCurrentViewControlAsActiveIfNecessary(mode, ButtonPrevious, ref Startup.LastPreviousButtonClicked);

        var offset = GetNextPreviousOffsetBasedOnCalendarViewMode(mode);
        var targetDate = GetCalendarNavigationTargetDate(OutlookViewControl.SelectedDate, mode, -offset);
        OutlookViewControl.GoToDate(targetDate.ToString(CultureInfo.InvariantCulture));
    }

    private void ButtonNext_Click(object sender, EventArgs e)
    {
        // get the view mode from the current ViewXML, this will tell us what calendar view we're in
        var mode = GetCurrentCalendarViewMode();

        SetCurrentViewControlAsActiveIfNecessary(mode, ButtonNext, ref Startup.LastNextButtonClicked);

        var offset = GetNextPreviousOffsetBasedOnCalendarViewMode(mode);
        var targetDate = GetCalendarNavigationTargetDate(OutlookViewControl.SelectedDate, mode, offset);
        OutlookViewControl.GoToDate(targetDate.ToString(CultureInfo.InvariantCulture));
    }



    // Terrible hack to get around a bug in the Outlook View Control where if you have more than one
    // calendar view active, GoToDate will not work on the instance it's called on, instead it will 
    // work on the last "active" view of the calendar, which may or may not be the current one.  
    // So to get around that, if the last clicked next button was not this one, we reset the 
    // calendar view to make it active, before using GoToDate.            
    private void SetCurrentViewControlAsActiveIfNecessary(CurrentCalendarView mode, Control button,
        ref Guid lastButtonGuidClicked)
    {
        if (!ShouldReactivateViewControl(InstanceManager.InstanceCount, (Guid)button.Tag!, lastButtonGuidClicked))
        {
            return;
        }

        var currentDate = OutlookViewControl.SelectedDate;

        switch (mode)
        {
            case CurrentCalendarView.Day:
                SetViewXml(Resources.DayXML);
                break;
            case CurrentCalendarView.Week:
                SetViewXml(Resources.WeekXML);
                break;
            case CurrentCalendarView.WorkWeek:
                SetViewXml(Resources.WorkWeekXML);
                break;
            case CurrentCalendarView.Month:
                SetViewXml(Resources.MonthXML);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
        }

        OutlookViewControl.GoToDate(currentDate.ToString(CultureInfo.InvariantCulture));
        lastButtonGuidClicked = (Guid)button.Tag;
    }


    private CurrentCalendarView GetCurrentCalendarViewMode()
    {
        return GetCalendarViewModeFromViewXml(OutlookViewControl.ViewXML);
    }


    private void TransparencySlider_ValueChanged(object sender, EventArgs args, decimal value)
    {
        var opacityVal = NormalizeOpacityPercentage(value);

        OpacityLabel.Text = Resources.Opacity + Math.Round(opacityVal * 100) + Resources.Percentage;

        Opacity = opacityVal;
        Preferences.Opacity = opacityVal;

        // Keep the other slider in sync
        TransparencyMenuSlider.Value = (int)(opacityVal * 100);
    }

    private void TransparencyMenuSlider_ValueChanged(object sender, EventArgs e)
    {
        var trackBar = (TrackBarMenuItem)sender;
        var opacityVal = NormalizeOpacityPercentage(trackBar.Value);

        // Keep the other slider in sync
        TransparencySlider.Value = (int)(opacityVal * 100);

        // Trigger the ValueChanged event for TransparencySlider to make sure it's persisted
        TransparencySlider_ValueChanged(TransparencySlider, EventArgs.Empty, (decimal)(opacityVal * 100));
    }


    private void WindowMessageTimer_Tick(object sender, EventArgs e)
    {
        // The menu opens when the right button is released; keep the window on top until it's closed.
        // Polling (rather than waiting for WM_NCACTIVATE) also covers the case where the window was already
        // active, where no activation message ever arrives after the menu closes.
        if ((MouseButtons & MouseButtons.Right) != 0 || PopupMenuDetector.IsMenuOpen())
        {
            return;
        }

        WindowMessageTimer.Enabled = false;
        _outlookContextMenuActivated = false;
        UnsafeNativeMethods.SendWindowToBack(this);
    }

    /// <summary>
    ///     Opens the virtual desktop selection dialog and moves the instance to the selected desktop.
    /// </summary>
    private void VirtualDesktopMenu_Click(object? sender, EventArgs e)
    {
        if (!VirtualDesktopManager.IsVirtualDesktopSupported)
        {
            MessageBox.Show(this,
                Resources.ResourceManager.GetString("VirtualDesktopFeatureNotSupported")!,
                Resources.ResourceManager.GetString("VirtualDesktopFeatureNotAvailableCaption")!,
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        try
        {
            using var dialog = new VirtualDesktopSelectionDialog();
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                if (dialog.ClearAssignment)
                {
                    // User wants to show on all desktops
                    _logger.Info($"User cleared virtual desktop assignment for instance {InstanceName}");

                    Preferences.VirtualDesktopId = Guid.Empty.ToString();

                    // Recreate the window handle to restore WS_EX_TOOLWINDOW style
                    RecreateHandle();

                    var restartResult = MessageBox.Show(this,
                        Resources.ResourceManager.GetString("VirtualDesktopAssignmentClearedMessage")!,
                        Resources.ResourceManager.GetString("SuccessCaption")!,
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question);

                    if (restartResult == DialogResult.Yes)
                    {
                        RestartApplication();
                    }
                }
                else if (dialog.SelectedDesktopId.HasValue)
                {
                    var desktopId = dialog.SelectedDesktopId.Value;

                    _logger.Info($"User selected desktop {desktopId} for instance {InstanceName}");

                    // Save the preference first
                    Preferences.VirtualDesktopId = desktopId.ToString();

                    // Recreate the window handle to apply the new window style
                    // (removing WS_EX_TOOLWINDOW so virtual desktop assignment works)
                    RecreateHandle();

                    // Now move the window to the selected desktop
                    if (VirtualDesktopManager.MoveWindowToDesktop(Handle, desktopId))
                    {
                        _logger.Info($"Successfully moved instance '{InstanceName}' to virtual desktop {desktopId}");

                        var restartResult = MessageBox.Show(this,
                            Resources.ResourceManager.GetString("VirtualDesktopAssignmentAppliedMessage")!,
                            Resources.ResourceManager.GetString("SuccessCaption")!,
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Question);

                        if (restartResult == DialogResult.Yes)
                        {
                            RestartApplication();
                        }
                    }
                    else
                    {
                        // Rollback the preference
                        Preferences.VirtualDesktopId = Guid.Empty.ToString();
                        RecreateHandle();

                        MessageBox.Show(this,
                            Resources.ResourceManager.GetString("VirtualDesktopMoveFailedMessage")!,
                            Resources.ResourceManager.GetString("OperationFailedCaption")!,
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error in VirtualDesktopMenu_Click");
            var errorFormat = Resources.ResourceManager.GetString("ErrorWithDetails")!;
            MessageBox.Show(this,
                string.Format(CultureInfo.CurrentCulture, errorFormat, ex.Message),
                Resources.ResourceManager.GetString("ErrorCaptionShort")!,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void ApplyLocalizedMenuText()
    {
        CalendarMenu.Text = Resources.Calendar;
        ContactsMenu.Text = Resources.Contacts;
        InboxMenu.Text = Resources.Inbox;
        NotesMenu.Text = Resources.Notes;
        TasksMenu.Text = Resources.Tasks;
        TodosMenu.Text = Resources.ResourceManager.GetString("TodoList")!;
        SelectFolderMenu.Text = Resources.SelectFolder;
        OutlookViewsMenu.Text = Resources.ResourceManager.GetString("OutlookViews")!;
        DefaultOutlookViewSubMenu.Text = Resources.ResourceManager.GetString("DefaultView")!;
        RenameInstanceMenu.Text = Resources.ResourceManager.GetString("RenameThisInstance")!;
        VirtualDesktopMenu.Text = Resources.ResourceManager.GetString("MoveToVirtualDesktop")!;
        RemoveInstanceMenu.Text = Resources.ResourceManager.GetString("RemoveThisInstance")!;
        HideShowMenu.Text = Resources.Hide;
        DisableEnableEditingMenu.Text = Resources.DisableEditing;
        ExitMenu.Text = Resources.Exit;
    }

    /// <summary>
    ///     Restarts the application.
    /// </summary>
    private static void RestartApplication()
    {
        var exePath = Application.ExecutablePath;
        System.Diagnostics.Process.Start(exePath);
        Application.Exit();
    }

    #endregion

    #region Properties

    private ResizeDirection _resizeDir = ResizeDirection.None;
    private List<View>? OutlookFolderViews { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public InstancePreferences Preferences { get; private set; }

    /// <summary>
    ///     Whether this window opened at the default position because its saved one isn't on any connected screen.
    /// </summary>
    internal bool IsAtFallbackPosition { get; private set; }

    private string InstanceName { get; set; }

    private ResizeDirection ResizeDir
    {
        get => _resizeDir;
        set
        {
            _resizeDir = value;

            Cursor = GetCursorForResizeDirection(value);
        }
    }


    #endregion
}
