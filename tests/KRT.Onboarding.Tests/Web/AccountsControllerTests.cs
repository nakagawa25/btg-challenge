using KRT.Onboarding.Domain.Accounts;
using KRT.Onboarding.Domain.Common;
using KRT.Onboarding.Service.Accounts;
using KRT.Onboarding.Web.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace KRT.Onboarding.Tests.Web;

public sealed class AccountsControllerTests
{
    private readonly IAccountService _accountService = Substitute.For<IAccountService>();
    private readonly AccountsController _controller;

    public AccountsControllerTests()
    {
        var services = new ServiceCollection().AddLogging().AddMvcCore().Services.BuildServiceProvider();

        _controller = new AccountsController(_accountService)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { RequestServices = services } }
        };
    }

    [Fact]
    public async Task Create_WhenServiceSucceeds_ReturnsCreatedWithLocation()
    {
        // Arrange
        var account = AccountResponse.FromAccount(new Account(TestData.HolderName, TestData.ValidCpf));
        var request = new CreateAccountRequest(TestData.HolderName, TestData.ValidCpf);
        _accountService.CreateAsync(request, Arg.Any<CancellationToken>()).Returns(Result.Success(account));

        // Act
        var response = await _controller.Create(request, CancellationToken.None);

        // Assert
        var created = Assert.IsType<CreatedAtActionResult>(response);
        Assert.Equal(nameof(AccountsController.GetById), created.ActionName);
        Assert.Equal(account.Id, created.RouteValues!["id"]);
        Assert.Equal(account, created.Value);
    }

    [Fact]
    public async Task GetById_WhenServiceFails_ReturnsProblemDetailsWithErrorCode()
    {
        // Arrange
        var id = Guid.NewGuid();
        _accountService.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(Result.Failure<AccountResponse>(AccountErrors.NotFound));

        // Act
        var response = await _controller.GetById(id, CancellationToken.None);

        // Assert
        var objectResult = Assert.IsType<ObjectResult>(response);
        var problemDetails = Assert.IsType<ProblemDetails>(objectResult.Value);
        Assert.Equal(StatusCodes.Status404NotFound, objectResult.StatusCode);
        Assert.Equal(AccountErrors.NotFound.Message, problemDetails.Detail);
        Assert.Equal(AccountErrors.NotFound.Code, problemDetails.Extensions["code"]);
    }

    [Fact]
    public async Task Delete_WhenServiceSucceeds_ReturnsNoContent()
    {
        // Arrange
        var id = Guid.NewGuid();
        _accountService.DeleteAsync(id, Arg.Any<CancellationToken>()).Returns(Result.Success());

        // Act
        var response = await _controller.Delete(id, CancellationToken.None);

        // Assert
        Assert.IsType<NoContentResult>(response);
    }
}
