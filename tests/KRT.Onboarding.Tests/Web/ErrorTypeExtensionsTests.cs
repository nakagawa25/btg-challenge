using KRT.Onboarding.Domain.Common;
using KRT.Onboarding.Web.Extensions;
using Microsoft.AspNetCore.Http;

namespace KRT.Onboarding.Tests.Web;

public sealed class ErrorTypeExtensionsTests
{
    [Theory]
    [InlineData(ErrorType.Validation, StatusCodes.Status400BadRequest)]
    [InlineData(ErrorType.NotFound, StatusCodes.Status404NotFound)]
    [InlineData(ErrorType.Conflict, StatusCodes.Status409Conflict)]
    [InlineData(ErrorType.None, StatusCodes.Status500InternalServerError)]
    public void ToStatusCode_MapsErrorTypeToHttpStatus(ErrorType errorType, int expectedStatusCode)
    {
        // Act
        var statusCode = errorType.ToStatusCode();

        // Assert
        Assert.Equal(expectedStatusCode, statusCode);
    }
}
