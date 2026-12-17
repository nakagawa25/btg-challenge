using KRT.Onboarding.Domain.Common;
using KRT.Onboarding.Web.Extensions;
using Microsoft.AspNetCore.Mvc;

namespace KRT.Onboarding.Web.Controllers;

/// <summary>
/// Translates business errors returned by the Result Pattern into RFC 7807 Problem Details responses.
/// </summary>
public abstract class ApiControllerBase : ControllerBase
{
    protected ObjectResult Problem(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        var statusCode = error.Type.ToStatusCode();
        var problemDetails = ProblemDetailsFactory.CreateProblemDetails(HttpContext, statusCode, detail: error.Message);
        problemDetails.Extensions["code"] = error.Code;

        return new ObjectResult(problemDetails) { StatusCode = statusCode };
    }
}
