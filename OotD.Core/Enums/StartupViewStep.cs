namespace OotD.Enums;

/// <summary>
///     The view state a startup applies after the saved named view has been attempted.
/// </summary>
public enum StartupViewStep
{
    /// <summary>The named view applied; keep its Outlook-side definition untouched.</summary>
    KeepNamedView,

    /// <summary>Restore the persisted ViewXML (the Calendar folder keeps one).</summary>
    ApplyPersistedViewXml,

    /// <summary>Clear the ViewXML so non-Calendar folders show their default view.</summary>
    ClearViewXml,

    /// <summary>No named view applied and nothing persisted; use the folder's default view XML.</summary>
    ApplyDefaultViewXml
}