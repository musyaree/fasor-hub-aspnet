using FasorHub.Infrastructure;
using FasorHub.Services;
using FasorHub.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FasorHub.Controllers.Manage;

// /manage-facilities: the facility list with its add, edit, delete, and type dialogs (issue #9)
[Authorize(Roles = Roles.Manager)]
public class FacilitiesController(FacilityService facilities, FacilityTypeService types) : AppController
{
    private const string Page = "/manage-facilities";
    private const string TypesPage = "/manage-facilities?types";

    // The dialogs are opened by the query string, so each one is a plain link
    [HttpGet("/manage-facilities")]
    public async Task<IActionResult> Index(long? edit, long? delete, long? editType)
    {
        var page = new FacilityDialogState();
        if (Request.Query.ContainsKey("add"))
        {
            page.Dialog = FacilityDialog.Form;
        }
        else if (edit is not null)
        {
            var editing = await facilities.FindAsync(edit.Value);
            if (editing is not null)
            {
                page.Dialog = FacilityDialog.Form;
                page.FormId = editing.Id;
                page.FormName = editing.Name;
                page.FormType = editing.TypeId;
                page.FormDescription = editing.Description;
            }
        }
        else if (delete is not null)
        {
            page.Dialog = FacilityDialog.Delete;
            page.DeleteId = delete;
        }
        else if (Request.Query.ContainsKey("types") || editType is not null)
        {
            page.Dialog = FacilityDialog.Types;
            var renaming = editType is null ? null : await types.FindAsync(editType.Value);
            if (renaming is not null)
            {
                page.TypeId = renaming.Id;
                page.TypeName = renaming.Name;
            }
        }
        return await ShowAsync(page);
    }

    [HttpPost("/manage-facilities/save")]
    public async Task<IActionResult> Save(long? id, string? name, long? type, string? description)
    {
        try
        {
            if (id is null)
            {
                await facilities.CreateAsync(name, type, description);
                FlashSuccess("p34");
            }
            else
            {
                await facilities.UpdateAsync(id.Value, name, type, description);
                FlashSuccess("p35");
            }
            return Redirect(Page);
        }
        catch (ValidationException e)
        {
            if (e.MessageKey == "p01")
            {
                FlashWarning("p01");
                return Redirect(Page);
            }
            return await ShowAsync(new FacilityDialogState
            {
                Dialog = FacilityDialog.Form,
                ErrorKey = e.MessageKey,
                FormId = id,
                FormName = name,
                FormType = type,
                FormDescription = description,
            });
        }
    }

    [HttpPost("/manage-facilities/delete")]
    public async Task<IActionResult> Delete(long? id)
    {
        if (id is not null)
        {
            try
            {
                await facilities.DeleteAsync(id.Value);
                FlashSuccess("p36");
            }
            catch (ValidationException e)
            {
                FlashError(e.MessageKey);
            }
        }
        return Redirect(Page);
    }

    [HttpPost("/manage-facilities/types/save")]
    public async Task<IActionResult> SaveType(long? id, string? name)
    {
        try
        {
            if (id is null)
            {
                await types.CreateAsync(name);
                FlashSuccess("p44");
            }
            else
            {
                await types.RenameAsync(id.Value, name);
                FlashSuccess("p45");
            }
            return Redirect(TypesPage);
        }
        catch (ValidationException e)
        {
            if (e.MessageKey == "p01")
            {
                FlashWarning("p01");
                return Redirect(TypesPage);
            }
            return await ShowAsync(new FacilityDialogState
            {
                Dialog = FacilityDialog.Types,
                TypeErrorKey = e.MessageKey,
                TypeId = id,
                TypeName = name,
            });
        }
    }

    [HttpPost("/manage-facilities/types/delete")]
    public async Task<IActionResult> DeleteType(long? id)
    {
        if (id is not null)
        {
            try
            {
                await types.DeleteAsync(id.Value);
                FlashSuccess("p46");
            }
            catch (ValidationException e)
            {
                FlashError(e.MessageKey);
            }
        }
        return Redirect(TypesPage);
    }

    private async Task<IActionResult> ShowAsync(FacilityDialogState state)
    {
        var list = await facilities.ListAsync();
        var toDelete = state.DeleteId is null ? null : list.FirstOrDefault(f => f.Facility.Id == state.DeleteId);
        var page = new FacilitiesPage
        {
            Facilities = list,
            Types = await types.ListAsync(),
            // A delete dialog for a facility that is already gone is not shown
            Dialog = state.Dialog == FacilityDialog.Delete && toDelete is null ? null : state.Dialog,
            ToDelete = toDelete,
            FormId = state.FormId,
            FormName = state.FormName,
            FormType = state.FormType,
            FormDescription = state.FormDescription,
            ErrorKey = state.ErrorKey,
            TypeId = state.TypeId,
            TypeName = state.TypeName,
            TypeErrorKey = state.TypeErrorKey,
        };
        return View("~/Views/Facilities/Index.cshtml", page);
    }

    // What the request asks the page to show, before the lists are loaded
    private sealed class FacilityDialogState
    {
        public string? Dialog { get; set; }
        public long? DeleteId { get; set; }
        public long? FormId { get; set; }
        public string? FormName { get; set; }
        public long? FormType { get; set; }
        public string? FormDescription { get; set; }
        public string? ErrorKey { get; set; }
        public long? TypeId { get; set; }
        public string? TypeName { get; set; }
        public string? TypeErrorKey { get; set; }
    }
}
