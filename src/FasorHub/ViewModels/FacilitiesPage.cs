namespace FasorHub.ViewModels;

public static class FacilityDialog
{
    public const string Form = "form";
    public const string Delete = "delete";
    public const string Types = "types";
}

// Everything the manage facilities page shows: the list, and at most one open dialog
public class FacilitiesPage
{
    public List<FacilityRow> Facilities { get; init; } = [];
    public List<FacilityTypeRow> Types { get; init; } = [];

    // One of FacilityDialog, or null when no dialog is open
    public string? Dialog { get; set; }
    public FacilityRow? ToDelete { get; set; }

    // The add or edit form: no id means a new facility
    public long? FormId { get; set; }
    public string? FormName { get; set; }
    public long? FormType { get; set; }
    public string? FormDescription { get; set; }
    public string? ErrorKey { get; set; }

    // The type form inside the types dialog: no id means a new type
    public long? TypeId { get; set; }
    public string? TypeName { get; set; }
    public string? TypeErrorKey { get; set; }
}
