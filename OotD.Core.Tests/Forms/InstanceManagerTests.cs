namespace OotD.Core.Tests.Forms;

using Microsoft.Win32;
using OotD.Forms;
using OotD.Preferences;
using OotD.Properties;

public class InstanceManagerTests : IDisposable
{
    private readonly string _originalRootPath = PreferencesRegistry.RootPath;
    private readonly string _testRootPath = $@"Software\OotDTests\{Guid.NewGuid():N}";

    public InstanceManagerTests()
    {
        // Redirect InstanceManager's registry reads to a throwaway key so tests are isolated
        // from (and never pollute) the real application's settings.
        PreferencesRegistry.RootPath = _testRootPath;
    }

    [Theory]
    [InlineData(new string[] { }, 0)]
    [InlineData(new[] { "AutoUpdate" }, 0)]
    [InlineData(new[] { "Instance1" }, 1)]
    [InlineData(new[] { "Instance1", "Instance2" }, 2)]
    [InlineData(new[] { "Instance1", "AutoUpdate", "Instance2" }, 2)]
    [InlineData(new[] { "Instance1", "Instance2", "AutoUpdate", "Instance3" }, 3)]
    public void InstanceCount_WithVariousScenarios_ShouldReturnExpectedCount(string[] instanceNames, int expectedCount)
    {
        using var productKey = Registry.CurrentUser.CreateSubKey(ProductRegistryPath);
        foreach (var instanceName in instanceNames)
        {
            productKey.CreateSubKey(instanceName).Dispose();
        }

        InstanceManager.InstanceCount.Should().Be(expectedCount);
    }

    [Fact]
    public void InstanceCount_WithOnlyAutoUpdateRegistryEntry_ShouldReturnZero()
    {
        // Arrange
        var baseline = InstanceManager.InstanceCount;
        using var productKey = Registry.CurrentUser.CreateSubKey(ProductRegistryPath);
        productKey.Should().NotBeNull();
        productKey!.CreateSubKey("AutoUpdate")!.Dispose();

        // Act
        var count = InstanceManager.InstanceCount;

        // Assert
        count.Should().Be(baseline);
    }

    [Fact]
    public void InstanceCount_WithMixedRegistryEntries_ShouldExcludeAutoUpdate()
    {
        // Arrange
        var baseline = InstanceManager.InstanceCount;
        var key1 = $"Test_{Guid.NewGuid():N}";
        var key2 = $"Test_{Guid.NewGuid():N}";

        using var productKey = Registry.CurrentUser.CreateSubKey(ProductRegistryPath);
        productKey.Should().NotBeNull();
        productKey!.CreateSubKey("AutoUpdate")!.Dispose();
        productKey.CreateSubKey(key1)!.Dispose();
        productKey.CreateSubKey(key2)!.Dispose();

        // Act
        var count = InstanceManager.InstanceCount;

        // Assert
        count.Should().Be(baseline + 2);
    }

    [Fact]
    public void FindNonOverlappingLocation_WithNoExistingWindows_ShouldReturnTopLeftOfWorkingArea()
    {
        // Arrange
        var workingArea = new Rectangle(100, 100, 800, 600);
        var size = new Size(300, 200);

        // Act
        var location = InstanceManagerPlacementPolicy.FindNonOverlappingLocation(workingArea, size, []);

        // Assert
        location.Should().Be(new Point(100, 100));
    }

    [Fact]
    public void FindNonOverlappingLocation_WithOccupiedTopLeft_ShouldReturnFirstAvailableSlot()
    {
        // Arrange
        var workingArea = new Rectangle(0, 0, 400, 300);
        var size = new Size(100, 100);
        var occupied = new[] { new Rectangle(0, 0, 100, 100) };

        // Act
        var location = InstanceManagerPlacementPolicy.FindNonOverlappingLocation(workingArea, size, occupied);

        // Assert
        // Step size is 30px; x=120 is the first non-overlapping candidate on row 0.
        location.Should().Be(new Point(120, 0));
    }

    [Fact]
    public void FindNonOverlappingLocation_WhenWorkingAreaOffset_ShouldRespectBounds()
    {
        // Arrange
        var workingArea = new Rectangle(1920, 0, 800, 600);
        var size = new Size(250, 150);
        var occupied = new[]
        {
            new Rectangle(1920, 0, 250, 150),
            new Rectangle(2160, 0, 250, 150)
        };

        // Act
        var location = InstanceManagerPlacementPolicy.FindNonOverlappingLocation(workingArea, size, occupied);
        var placed = new Rectangle(location, size);

        // Assert
        workingArea.Contains(placed).Should().BeTrue();
        occupied.Any(existing => existing.IntersectsWith(placed)).Should().BeFalse();
    }

    [Fact]
    public void FindSnappedLocation_WithNoOccupiedWindows_ShouldReturnNull()
    {
        // Arrange
        var workingArea = new Rectangle(0, 0, 1000, 800);
        var size = new Size(100, 100);

        // Act
        var location = InstanceManagerPlacementPolicy.FindSnappedLocation(workingArea, size, []);

        // Assert
        location.Should().BeNull();
    }

    [Fact]
    public void FindSnappedLocation_WithSingleWindow_ShouldPlaceFlushToTheRight()
    {
        // Arrange
        var workingArea = new Rectangle(0, 0, 1000, 800);
        var size = new Size(100, 100);
        var occupied = new[] { new Rectangle(100, 100, 200, 200) };

        // Act
        var location = InstanceManagerPlacementPolicy.FindSnappedLocation(workingArea, size, occupied);

        // Assert
        // Every side of a square anchor is equally close, so the right-first tie-break decides.
        location.Should().Be(new Point(300, 100));
    }

    [Fact]
    public void FindSnappedLocation_WhenRightSideIsOffScreen_ShouldPlaceOnTheClosestOtherSide()
    {
        // Arrange
        var workingArea = new Rectangle(0, 0, 1000, 800);
        var size = new Size(150, 150);
        var occupied = new[] { new Rectangle(800, 0, 200, 300) };

        // Act
        var location = InstanceManagerPlacementPolicy.FindSnappedLocation(workingArea, size, occupied);

        // Assert
        // The anchor is taller than it is wide, so its left side is closer to its center than its bottom.
        location.Should().Be(new Point(650, 0));
    }

    [Fact]
    public void FindSnappedLocation_WhenOnlyBelowFits_ShouldAlignToTheLeftEdge()
    {
        // Arrange
        var workingArea = new Rectangle(0, 0, 1000, 800);
        var size = new Size(300, 200);
        var occupied = new[] { new Rectangle(0, 0, 1000, 200) };

        // Act
        var location = InstanceManagerPlacementPolicy.FindSnappedLocation(workingArea, size, occupied);

        // Assert
        location.Should().Be(new Point(0, 200));
    }

    [Fact]
    public void FindSnappedLocation_WithTwoWindowsInARow_ShouldFillBelowToKeepTheGroupCompact()
    {
        // Arrange
        var workingArea = new Rectangle(0, 0, 1000, 800);
        var size = new Size(100, 100);
        var occupied = new[]
        {
            new Rectangle(0, 0, 100, 100),
            new Rectangle(100, 0, 100, 100)
        };

        // Act
        var location = InstanceManagerPlacementPolicy.FindSnappedLocation(workingArea, size, occupied);

        // Assert
        location.Should().Be(new Point(0, 100));
    }

    [Fact]
    public void FindSnappedLocation_WhenNoEdgeHasRoom_ShouldReturnNull()
    {
        // Arrange
        var workingArea = new Rectangle(0, 0, 300, 300);
        var size = new Size(100, 100);
        var occupied = new[] { new Rectangle(0, 0, 300, 300) };

        // Act
        var location = InstanceManagerPlacementPolicy.FindSnappedLocation(workingArea, size, occupied);

        // Assert
        location.Should().BeNull();
    }

    [Fact]
    public void FindNonOverlappingLocation_WhenScreenIsSaturated_ShouldReturnInBoundsBestFallback()
    {
        // Arrange
        var workingArea = new Rectangle(0, 0, 300, 300);
        var size = new Size(200, 200);
        var occupied = new[]
        {
            new Rectangle(0, 0, 200, 200),
            new Rectangle(100, 0, 200, 200),
            new Rectangle(0, 100, 200, 200),
            new Rectangle(100, 100, 200, 200)
        };

        // Act
        var location = InstanceManagerPlacementPolicy.FindNonOverlappingLocation(workingArea, size, occupied);
        var placed = new Rectangle(location, size);

        // Assert
        workingArea.Contains(placed).Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 0, 600, 400, 200, 120)]
    [InlineData(100, 50, 800, 600, 250, 200)]
    [InlineData(1920, 0, 700, 500, 300, 180)]
    public void FindNonOverlappingLocation_WithVariousBounds_ShouldRespectPlacementInvariants(
        int left,
        int top,
        int width,
        int height,
        int windowWidth,
        int windowHeight)
    {
        // Arrange
        var workingArea = new Rectangle(left, top, width, height);
        var size = new Size(windowWidth, windowHeight);
        var occupied = new[]
        {
            new Rectangle(left, top, windowWidth, windowHeight),
            new Rectangle(left + Math.Min(120, Math.Max(0, width - windowWidth)), top,
                windowWidth, windowHeight)
        };

        // Act
        var location1 = InstanceManagerPlacementPolicy.FindNonOverlappingLocation(workingArea, size, occupied);
        var location2 = InstanceManagerPlacementPolicy.FindNonOverlappingLocation(workingArea, size, occupied);
        var placed = new Rectangle(location1, size);

        // Assert
        // Deterministic for same inputs.
        location1.Should().Be(location2);

        // Always remain in working area.
        workingArea.Contains(placed).Should().BeTrue();

        // If there exists at least one valid non-overlapping slot, result should not overlap.
        var hasFreeSlot = HasNonOverlappingCandidate(workingArea, size, occupied);
        if (hasFreeSlot)
        {
            occupied.Any(existing => existing.IntersectsWith(placed)).Should().BeFalse();
        }
    }

    [Fact]
    public void OrderWorkingAreas_WhenCurrentAreaPresent_ShouldPlaceCurrentAreaFirst()
    {
        // Arrange
        var current = new Rectangle(1920, 0, 800, 600);
        var areas = new[]
        {
            new Rectangle(0, 0, 1920, 1080),
            current,
            new Rectangle(2720, 0, 800, 600)
        };

        // Act
        var ordered = InstanceManagerPlacementPolicy.OrderWorkingAreas(current, areas);

        // Assert
        ordered[0].Should().Be(current);
    }

    [Fact]
    public void OrderWorkingAreas_WhenCurrentAreaMissing_ShouldPreserveOriginalOrder()
    {
        // Arrange
        var current = new Rectangle(999, 999, 100, 100);
        var area1 = new Rectangle(0, 0, 1000, 800);
        var area2 = new Rectangle(1000, 0, 1000, 800);
        var areas = new[] { area1, area2 };

        // Act
        var ordered = InstanceManagerPlacementPolicy.OrderWorkingAreas(current, areas);

        // Assert
        ordered.Should().Equal(area1, area2);
    }

    [Fact]
    public void SpreadFallbackWindows_WithSeveralAtTheFallbackPosition_ShouldSeparateThem()
    {
        // Arrange
        var fallback = new InstanceManagerPlacementPolicy.LoadedWindow(new Rectangle(100, 100, 500, 300), null, true);

        // Act
        var result = SpreadFallbackWindows(fallback, fallback, fallback);

        // Assert
        var bounds = result.Select(location => new Rectangle(location, fallback.Bounds.Size)).ToArray();
        bounds[0].Should().Be(fallback.Bounds);
        bounds.Should().OnlyContain(window => _primaryArea.Contains(window));
        bounds[0].IntersectsWith(bounds[1]).Should().BeFalse();
        bounds[0].IntersectsWith(bounds[2]).Should().BeFalse();
        bounds[1].IntersectsWith(bounds[2]).Should().BeFalse();
    }

    [Fact]
    public void SpreadFallbackWindows_WithOverlappingSavedPositions_ShouldLeaveThemAlone()
    {
        // Arrange - a deliberate (or rounding) overlap on the second screen
        var first = new InstanceManagerPlacementPolicy.LoadedWindow(new Rectangle(2000, 100, 700, 500), null, false);
        var second = new InstanceManagerPlacementPolicy.LoadedWindow(new Rectangle(2695, 100, 700, 500), null, false);

        // Act
        var result = SpreadFallbackWindows(first, second);

        // Assert
        result.Should().Equal(first.Bounds.Location, second.Bounds.Location);
    }

    [Fact]
    public void SpreadFallbackWindows_WhenASavedWindowIsInTheWay_ShouldMoveOnlyTheFallbackWindow()
    {
        // Arrange - the saved window comes last, so it must be accounted for before the fallback one is placed
        var fallback = new InstanceManagerPlacementPolicy.LoadedWindow(new Rectangle(100, 100, 700, 500), null, true);
        var saved = new InstanceManagerPlacementPolicy.LoadedWindow(new Rectangle(300, 100, 700, 500), null, false);

        // Act
        var result = SpreadFallbackWindows(fallback, saved);

        // Assert
        result[1].Should().Be(saved.Bounds.Location);
        new Rectangle(result[0], fallback.Bounds.Size).IntersectsWith(saved.Bounds).Should().BeFalse();
    }

    [Theory]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(false, false, true)]
    public void SpreadFallbackWindows_WithVirtualDesktops_ShouldOnlySeparateWindowsVisibleTogether(
        bool firstAssigned, bool secondAssigned, bool expectMoved)
    {
        // Arrange
        var bounds = new Rectangle(100, 100, 700, 500);
        var first = new InstanceManagerPlacementPolicy.LoadedWindow(bounds, firstAssigned ? Guid.NewGuid() : null, true);
        var second = new InstanceManagerPlacementPolicy.LoadedWindow(bounds, secondAssigned ? Guid.NewGuid() : null, true);

        // Act
        var result = SpreadFallbackWindows(first, second);

        // Assert
        (result[1] != bounds.Location).Should().Be(expectMoved);
    }

    private static readonly Rectangle _primaryArea = new(0, 0, 1920, 1040);

    private static Point[] SpreadFallbackWindows(params InstanceManagerPlacementPolicy.LoadedWindow[] windows)
    {
        return InstanceManagerPlacementPolicy.SpreadFallbackWindows(windows, _primaryArea,
            [_primaryArea, new Rectangle(1920, 0, 1920, 1040)]);
    }

    [Fact]
    public void FilterInstanceNames_ShouldExcludeAutoUpdate()
    {
        // Arrange
        var subKeyNames = new[] { "AutoUpdate", "Default Instance", "Work", "Home" };

        // Act
        var result = InstanceManagerTrayPolicy.FilterInstanceNames(subKeyNames).ToArray();

        // Assert
        result.Should().Equal("Default Instance", "Work", "Home");
    }

    [Theory]
    [InlineData(0, new string[0], "Default Instance", "Default Instance")]
    [InlineData(1, new[] { "Default Instance" }, "Fallback", "Default Instance")]
    [InlineData(1, new[] { "AutoUpdate" }, "Default Instance", "Default Instance")]
    [InlineData(2, new[] { "AutoUpdate", "Instance1" }, "Default Instance", "Default Instance")]
    public void ResolveSingleInstanceName_WithVariousInputs_ReturnsExpectedName(int instanceCount,
        string[] subKeyNames,
        string defaultInstanceName,
        string expected)
    {
        // Act
        var result = InstanceManagerTrayPolicy.ResolveSingleInstanceName(instanceCount, subKeyNames, defaultInstanceName);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void TrimSingleInstanceMenuItems_ShouldRemoveItemsBeforeCalendarMenu()
    {
        // Arrange
        using var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("Add") { Name = "AddInstanceMenu" });
        menu.Items.Add(new ToolStripMenuItem("About") { Name = "AboutMenu" });
        menu.Items.Add(new ToolStripMenuItem("Calendar") { Name = "CalendarMenu" });
        menu.Items.Add(new ToolStripMenuItem("Inbox") { Name = "InboxMenu" });

        // Act
        InstanceManagerTrayPolicy.TrimSingleInstanceMenuItems(menu);

        // Assert
        menu.Items.Cast<ToolStripItem>().Select(item => item.Name)
            .Should().Equal("CalendarMenu", "InboxMenu");
    }

    [Fact]
    public void ConfigureSingleInstanceMenu_RepeatedTransitionsPreserveItemsAndHandlers()
    {
        using var menu = CreateInstanceMenu();
        var clicked = new List<string>();
        var handlers = new[] { "AddInstanceMenu", "StartWithWindows", "LockPositionMenu", "CheckForUpdatesMenu",
            "AboutMenu", "ResetConfigMenu" }.ToDictionary(name => name,
            name => new EventHandler((_, _) => clicked.Add(name)));

        InstanceManagerTrayPolicy.ConfigureSingleInstanceMenu(menu, handlers);
        var originalOrder = menu.Items.Cast<ToolStripItem>().Select(item => item.Name).ToArray();

        using var firstSubmenu = InstanceManagerTrayPolicy.CreateInstanceSubmenu(menu, "Work");
        using var secondSubmenu = InstanceManagerTrayPolicy.CreateInstanceSubmenu(menu, "Work");
        menu.Items.Cast<ToolStripItem>().Count(item => item.Name == "Work").Should().Be(1);
        menu.Items.Cast<ToolStripItem>().Count(item => item.Name == "AddInstanceSeparator").Should().Be(1);
        menu.Items["RemoveInstanceMenu"]!.Available.Should().BeTrue();
        menu.Items["RenameInstanceMenu"]!.Available.Should().BeTrue();
        menu.Items["ExitMenu"]!.Available.Should().BeFalse();
        menu.Items["Separator6"]!.Available.Should().BeFalse();
        menu.Items["Work"]!.BackColor.Should().Be(SystemColors.ControlLight);
        secondSubmenu.DropDown.Should().BeSameAs(menu);
        foreach (var name in handlers.Keys.Where(name => name != "ResetConfigMenu"))
        {
            menu.Items[name]!.Available.Should().BeFalse();
        }

        InstanceManagerTrayPolicy.ConfigureSingleInstanceMenu(menu, handlers);
        InstanceManagerTrayPolicy.ConfigureSingleInstanceMenu(menu, handlers);

        menu.Items.Cast<ToolStripItem>().Select(item => item.Name).Should().Equal(originalOrder);
        menu.Items["RemoveInstanceMenu"]!.Available.Should().BeFalse();
        menu.Items["RenameInstanceMenu"]!.Available.Should().BeFalse();
        menu.Items["ExitMenu"]!.Available.Should().BeTrue();
        menu.Items["Separator6"]!.Available.Should().BeTrue();
        foreach (var name in handlers.Keys)
        {
            menu.Items[name]!.Available.Should().BeTrue();
            menu.Items[name]!.PerformClick();
        }

        clicked.Should().Equal(handlers.Keys);
    }

    [Fact]
    public void ConfigureSingleInstanceMenu_PreservesExistingAddItemAndSeparator()
    {
        using var menu = CreateInstanceMenu();
        var clicks = 0;
        var addItem = new ToolStripMenuItem("Add", null, (_, _) => clicks++, "AddInstanceMenu");
        var separator = new ToolStripSeparator { Name = "AddInstanceSeparator" };
        menu.Items.Insert(1, addItem);
        menu.Items.Insert(2, separator);
        var handlers = new[] { "StartWithWindows", "LockPositionMenu", "CheckForUpdatesMenu", "AboutMenu",
            "ResetConfigMenu" }.ToDictionary(name => name, _ => new EventHandler((_, _) => { }));

        InstanceManagerTrayPolicy.ConfigureSingleInstanceMenu(menu, handlers);
        InstanceManagerTrayPolicy.ConfigureSingleInstanceMenu(menu, handlers);

        menu.Items["AddInstanceMenu"].Should().BeSameAs(addItem);
        menu.Items["AddInstanceSeparator"].Should().BeSameAs(separator);
        menu.Items.Cast<ToolStripItem>().Count(item => item.Name == "AddInstanceSeparator").Should().Be(1);
        addItem.PerformClick();
        clicks.Should().Be(1);
    }

    [Fact]
    public void CreateInstanceSubmenu_WithoutSharedItemsAddsHeaderAndSeparatorOnce()
    {
        using var menu = CreateInstanceMenu();

        using var submenu = InstanceManagerTrayPolicy.CreateInstanceSubmenu(menu, "Home");
        using var repeatedSubmenu = InstanceManagerTrayPolicy.CreateInstanceSubmenu(menu, "Home");

        menu.Items[0].Name.Should().Be("Home");
        menu.Items[1].Name.Should().Be("AddInstanceSeparator");
        menu.Items.Cast<ToolStripItem>().Count(item => item.Name == "Home").Should().Be(1);
        menu.Items.Cast<ToolStripItem>().Count(item => item.Name == "AddInstanceSeparator").Should().Be(1);
        repeatedSubmenu.Text.Should().Be("Home");
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    [InlineData(false, 2)]
    public void ShowHideInstances_UpdatesEveryWindowAndMenu(bool initiallyVisible, int instanceCount)
    {
        using var firstForm = new VisibilityTestForm();
        using var secondForm = new VisibilityTestForm();
        using var firstMenu = CreateInstanceMenu();
        using var secondMenu = CreateInstanceMenu();
        using var globalMenu = CreateInstanceMenu();
        var menu = instanceCount == 1 ? firstMenu : globalMenu;
        menu.Items["HideShowMenu"]!.Text = initiallyVisible
            ? instanceCount == 1 ? Resources.Hide : Resources.HideAll
            : instanceCount == 1 ? Resources.Show : Resources.ShowAll;
        var instances = new List<(Form Form, ContextMenuStrip Menu)> { (firstForm, firstMenu) };
        if (instanceCount == 2)
        {
            instances.Add((secondForm, secondMenu));
        }

        InstanceManagerTrayPolicy.ShowHideInstances(menu, instances);

        firstForm.RequestedVisibility.Should().Be(!initiallyVisible);
        firstMenu.Items["HideShowMenu"]!.Text.Should().Be(initiallyVisible ? Resources.Show : Resources.Hide);
        if (instanceCount == 2)
        {
            secondForm.RequestedVisibility.Should().Be(!initiallyVisible);
            secondMenu.Items["HideShowMenu"]!.Text.Should().Be(initiallyVisible ? Resources.Show : Resources.Hide);
            menu.Items["HideShowMenu"]!.Text.Should().Be(initiallyVisible ? Resources.ShowAll : Resources.HideAll);
        }
    }

    [Fact]
    public void ShowHideInstances_UnknownLabelDoesNothing()
    {
        using var form = new VisibilityTestForm();
        using var menu = CreateInstanceMenu();
        menu.Items["HideShowMenu"]!.Text = "Unknown";

        InstanceManagerTrayPolicy.ShowHideInstances(menu, new[] { ((Form)form, menu) });

        form.RequestedVisibility.Should().BeNull();
        menu.Items["HideShowMenu"]!.Text.Should().Be("Unknown");
    }

    private sealed class VisibilityTestForm : Form
    {
        public bool? RequestedVisibility { get; private set; }

        protected override void SetVisibleCore(bool value)
        {
            RequestedVisibility = value;
        }
    }

    private static ContextMenuStrip CreateInstanceMenu()
    {
        var menu = new ContextMenuStrip();
        foreach (var name in new[] { "CalendarMenu", "InboxMenu", "ContactsMenu", "TasksMenu", "NotesMenu",
                     "Separator1", "DateMenu", "Separator2", "PreferencesMenu", "Separator3", "HideShowMenu",
                     "DisableEnableEditingMenu", "Separator4", "OpacityMenu", "Separator5", "RemoveInstanceMenu",
                     "RenameInstanceMenu", "Separator6", "ExitMenu" })
        {
            menu.Items.Add(new ToolStripMenuItem(name) { Name = name });
        }

        return menu;
    }

    [Fact]
    public void TrimSingleInstanceMenuItems_WhenCalendarMenuMissing_ShouldClearMenu()
    {
        // Arrange
        using var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("Add") { Name = "AddInstanceMenu" });
        menu.Items.Add(new ToolStripMenuItem("About") { Name = "AboutMenu" });

        // Act
        InstanceManagerTrayPolicy.TrimSingleInstanceMenuItems(menu);

        // Assert
        menu.Items.Count.Should().Be(0);
    }

    [Fact]
    public void ReorderBottomMenuItems_ShouldMoveExistingAboutAndCheckForUpdatesAboveRestoreDefaults()
    {
        // Arrange
        using var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("Start") { Name = "StartWithWindows" });
        menu.Items.Add(new ToolStripMenuItem("Restore") { Name = "ResetConfigMenu" });
        menu.Items.Add(new ToolStripMenuItem("Exit") { Name = "ExitMenu" });
        menu.Items.Add(new ToolStripMenuItem("About") { Name = "AboutMenu" });
        menu.Items.Add(new ToolStripMenuItem("Updates") { Name = "CheckForUpdatesMenu" });

        // Act
        InstanceManagerTrayPolicy.ReorderBottomMenuItems(
            menu,
            () => throw new InvalidOperationException("About should already exist"),
            () => throw new InvalidOperationException("Check for updates should already exist"));

        // Assert
        menu.Items.Cast<ToolStripItem>().Select(item => item.Name)
            .Should().Equal("StartWithWindows", "AboutMenu", "CheckForUpdatesMenu", "ResetConfigMenu",
                "ExitMenu");
    }

    [Fact]
    public void ReorderBottomMenuItems_ShouldCreateMissingSharedItemsBeforeRestoreDefaults()
    {
        // Arrange
        using var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("Start") { Name = "StartWithWindows" });
        menu.Items.Add(new ToolStripMenuItem("Restore") { Name = "ResetConfigMenu" });
        menu.Items.Add(new ToolStripMenuItem("Exit") { Name = "ExitMenu" });

        // Act
        InstanceManagerTrayPolicy.ReorderBottomMenuItems(
            menu,
            () => new ToolStripMenuItem("About") { Name = "AboutMenu" },
            () => new ToolStripMenuItem("Updates") { Name = "CheckForUpdatesMenu" });

        // Assert
        menu.Items.Cast<ToolStripItem>().Select(item => item.Name)
            .Should().Equal("StartWithWindows", "AboutMenu", "CheckForUpdatesMenu", "ResetConfigMenu",
                "ExitMenu");
    }

    [Fact]
    public void ReorderBottomMenuItems_WhenRestoreDefaultsMissing_ShouldLeaveMenuUnchanged()
    {
        // Arrange
        using var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("Start") { Name = "StartWithWindows" });
        menu.Items.Add(new ToolStripMenuItem("Exit") { Name = "ExitMenu" });

        // Act
        InstanceManagerTrayPolicy.ReorderBottomMenuItems(
            menu,
            () => new ToolStripMenuItem("About") { Name = "AboutMenu" },
            () => new ToolStripMenuItem("Updates") { Name = "CheckForUpdatesMenu" });

        // Assert
        menu.Items.Cast<ToolStripItem>().Select(item => item.Name)
            .Should().Equal("StartWithWindows", "ExitMenu");
    }

    private static bool HasNonOverlappingCandidate(Rectangle workingArea, Size windowSize,
        IReadOnlyCollection<Rectangle> occupied)
    {
        var maxX = Math.Max(workingArea.Left, workingArea.Right - windowSize.Width);
        var maxY = Math.Max(workingArea.Top, workingArea.Bottom - windowSize.Height);

        for (var y = workingArea.Top; y <= maxY; y += 30)
        {
            for (var x = workingArea.Left; x <= maxX; x += 30)
            {
                var candidate = new Rectangle(x, y, windowSize.Width, windowSize.Height);
                if (!occupied.Any(existing => existing.IntersectsWith(candidate)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public void Dispose()
    {
        PreferencesRegistry.RootPath = _originalRootPath;
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(_testRootPath, false);
        }
        catch
        {
            // ignore cleanup failures
        }

        GC.SuppressFinalize(this);
    }

    private string ProductRegistryPath => _testRootPath;
}
