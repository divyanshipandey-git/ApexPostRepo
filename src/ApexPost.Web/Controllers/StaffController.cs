using ApexPost.Application.Abstractions.Repositories;
using ApexPost.Application.Services.Staff;
using ApexPost.Domain.Entities;
using ApexPost.Web.Models.Staff;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ApexPost.Web.Security;
using ApexPost.Web.Filters;

namespace ApexPost.Web.Controllers;

[Authorize(Roles = nameof(StaffRole.Administrator))]
[IpAllowlistProtected("Security:AdminAllowedIps")]
public sealed class StaffController(
    StaffService staffService,
    IBranchRepository branchRepository) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var staff = await staffService.GetAllAsync(cancellationToken);
        var branches = await branchRepository.GetAllAsync(cancellationToken);
        return View(new StaffManagementViewModel
        {
            BranchCodes = branches.Select(branch => branch.Code.Value).ToArray(),
            Staff = staff.OrderBy(staff => staff.Name, StringComparer.OrdinalIgnoreCase)
                .Select(staff => new StaffRowViewModel(
                    staff.Id, staff.Name, staff.Email, staff.Role, staff.HomeBranchCode.Value, staff.IsActive))
                .ToArray()
        });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id, CancellationToken cancellationToken)
    {
        var staff = await staffService.GetByIdAsync(id, cancellationToken);
        if (staff is null)
        {
            return NotFound();
        }

        var model = await AddOptionsAsync(new StaffManagementViewModel
        {
            StaffId = staff.Id,
            Name = staff.Name,
            Email = staff.Email,
            Role = staff.Role,
            BranchCode = staff.HomeBranchCode.Value
        }, cancellationToken);
        return View("Index", model);
    }

    [HttpPost]
    [RedisplayInvalidModelState]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(StaffManagementViewModel model, CancellationToken cancellationToken)
    {
        var creating = string.IsNullOrWhiteSpace(model.StaffId);
        if (creating && string.IsNullOrWhiteSpace(model.InitialPassword))
        {
            ModelState.AddModelError(nameof(model.InitialPassword), "Set an initial password of at least 12 characters.");
        }

        if (!ModelState.IsValid)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return View("Index", await AddOptionsAsync(model, cancellationToken));
        }

        try
        {
            if (creating)
            {
                model.StaffId = Guid.NewGuid().ToString("N");
                await staffService.CreateAsync(
                    model.StaffId, model.Name, model.Email, model.Role!.Value, model.BranchCode,
                    model.InitialPassword!, cancellationToken);
            }
            else if (!await staffService.UpdateProfileAsync(
                         model.StaffId!, model.Name, model.Email, model.Role!.Value, model.BranchCode, cancellationToken))
            {
                return NotFound();
            }
        }
        catch (ArgumentException exception)
        {
            ModelState.AddModelError(string.Empty, exception.Message);
            Response.StatusCode = StatusCodes.Status400BadRequest;
            model.InitialPassword = null;
            return View("Index", await AddOptionsAsync(model, cancellationToken));
        }
        catch (InvalidOperationException exception)
        {
            ModelState.AddModelError(string.Empty, exception.Message);
            Response.StatusCode = StatusCodes.Status400BadRequest;
            model.InitialPassword = null;
            return View("Index", await AddOptionsAsync(model, cancellationToken));
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(string staffId, bool active, CancellationToken cancellationToken)
    {
        if (!await staffService.SetActiveStatusAsync(staffId, active, cancellationToken))
        {
            return NotFound();
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<StaffManagementViewModel> AddOptionsAsync(
        StaffManagementViewModel model,
        CancellationToken cancellationToken)
    {
        model.BranchCodes = (await branchRepository.GetAllAsync(cancellationToken))
            .Select(branch => branch.Code.Value).ToArray();
        model.Staff = (await staffService.GetAllAsync(cancellationToken))
            .OrderBy(staff => staff.Name, StringComparer.OrdinalIgnoreCase)
            .Select(staff => new StaffRowViewModel(
                staff.Id, staff.Name, staff.Email, staff.Role, staff.HomeBranchCode.Value, staff.IsActive))
            .ToArray();
        return model;
    }
}
