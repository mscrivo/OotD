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
    // A picked view with no later Day/Week/Month choice is left alone so its filter survives (#172).
    [InlineData(true, "", "Calendar", null)]
    [InlineData(true, "", "Inbox", null)]
    // A Day/Week/Month choice made in OotD is restored even though the saved view name also applies.
    [InlineData(true, "<week />", "Calendar", "<week />")]
    [InlineData(false, "<week />", "Calendar", "<week />")]
    // A leftover calendar choice never reaches another folder.
    [InlineData(true, "<week />", "Inbox", null)]
    [InlineData(false, "<week />", "Inbox", "")]
    // Nothing saved, e.g. on first run.
    [InlineData(false, "", "Calendar", "<month />")]
    [InlineData(false, "", "Inbox", "")]
    public void GetStartupViewXml_WithVariousStates_ReturnsExpectedXml(
        bool namedViewApplied,
        string? persistedViewXml,
        string folderName,
        string? expected)
    {
        // Act
        var result = MainFormViewXmlPolicy.GetStartupViewXml(namedViewApplied, persistedViewXml, folderName,
            "Calendar", "<month />");

        // Assert
        result.Should().Be(expected);
    }
}
