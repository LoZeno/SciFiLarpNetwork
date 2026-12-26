using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Api.Workbenches;

/// <summary>
/// Refuses an unknown workbench, and a character that neither owns the access flag of the addressed workbench nor finds
/// it open to everyone (SPEC-55). Use it together with <see cref="RequireCharacterSessionAttribute"/>, which always runs
/// first.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class RequireWorkbenchAccessAttribute : TypeFilterAttribute
{
    private const int AfterTheSessionCheck = 1;

    public RequireWorkbenchAccessAttribute()
        : base(typeof(WorkbenchAccessFilter)) =>
        Order = AfterTheSessionCheck;
}
