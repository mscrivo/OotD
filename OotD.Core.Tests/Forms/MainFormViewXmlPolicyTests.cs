namespace OotD.Core.Tests.Forms;

using OotD.Enums;
using OotD.Forms;

public class MainFormViewXmlPolicyTests
{
    [Theory]
    [InlineData(FolderViewType.Calendar, false)] // the Calendar keeps its custom month/day ViewXML
    [InlineData(FolderViewType.Inbox, true)]
    [InlineData(FolderViewType.Contacts, true)]
    [InlineData(FolderViewType.Notes, true)]
    [InlineData(FolderViewType.Tasks, true)]
    [InlineData(FolderViewType.Todo, true)]
    public void ShouldClearViewXmlForFolderType_ClearsForEveryNonCalendarFolder(
        FolderViewType folderViewType,
        bool expected)
    {
        MainFormViewXmlPolicy.ShouldClearViewXmlForFolderType(folderViewType).Should().Be(expected);
    }


    [Theory]
    [InlineData("Calendar", "Calendar", true)]
    [InlineData("Tasks", "Calendar", false)]
    [InlineData("To-Do List", "Calendar", false)]
    [InlineData("Notes", "Calendar", false)]
    [InlineData("Inbox", "Calendar", false)]
    [InlineData("Custom Folder", "Calendar", false)]
    [InlineData("calendar", "Calendar", false)]
    [InlineData("Calendar", "calendar", false)]
    [InlineData(null, "Calendar", false)]
    [InlineData("Calendar", null, false)]
    [InlineData("", "Calendar", false)]
    [InlineData("Calendar", "", false)]
    public void ShouldPersistViewXmlForFolder_WithVariousFolderNames_ReturnsExpectedResult(
        string? folderName,
        string? calendarFolderName,
        bool expected)
    {
        // Act
        var result = MainFormViewXmlPolicy.ShouldPersistViewXmlForFolder(folderName, calendarFolderName);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    // A named view that applied wins: the persisted ViewXML must not replace its filter and column layout (#172).
    [InlineData(true, true, true, StartupViewStep.KeepNamedView)]
    [InlineData(true, true, false, StartupViewStep.KeepNamedView)]
    [InlineData(true, false, true, StartupViewStep.KeepNamedView)]
    // Without a usable named view, the persisted ViewXML is restored for the Calendar and cleared elsewhere.
    [InlineData(false, true, true, StartupViewStep.ApplyPersistedViewXml)]
    [InlineData(false, true, false, StartupViewStep.ClearViewXml)]
    // Nothing persisted and no named view: fall back to the folder's default view XML.
    [InlineData(false, false, true, StartupViewStep.ApplyDefaultViewXml)]
    [InlineData(false, false, false, StartupViewStep.ApplyDefaultViewXml)]
    public void ChooseStartupViewStep_WithVariousStates_ReturnsExpectedStep(
        bool namedViewApplied,
        bool hasPersistedViewXml,
        bool persistViewXmlForFolder,
        StartupViewStep expected)
    {
        // Act
        var result = MainFormViewXmlPolicy.ChooseStartupViewStep(namedViewApplied, hasPersistedViewXml,
            persistViewXmlForFolder);

        // Assert
        result.Should().Be(expected);
    }
}
