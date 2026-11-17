using System.Security.Claims;
using AIT.Packages.SSLCommerz.Response;
using API.Controllers;
using API.Data;
using API.Entities;
using API.Interfaces;
using Hangfire;
using MassTransit;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;
using NSubstitute;

namespace API.Tests;

/// <summary>
/// Security regressions from November 2026:
/// 1. The anonymous SSLCommerz callbacks used to put a login JWT for the transaction owner in the
///    redirect URL, so anyone who knew a tran_id could sign in as that user.
/// 2. The voucher download had no login or ownership check.
/// </summary>
public sealed class PaymentAndVoucherSecurityTests
{
    private const string FrontendUrl = "https://app.example";
    private const string OwnerId = "owner-id";
    private const string TranId = "7f3c9a12-0000-0000-0000-000000000001";

    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly IPaymentRepository _payments = Substitute.For<IPaymentRepository>();

    public PaymentAndVoucherSecurityTests()
    {
        _uow.PaymentRepository.Returns(_payments);
        _payments.GetByTranIdAsync(TranId)
            .Returns(new PaymentTransaction { TranId = TranId, UserId = OwnerId, Status = "SUCCESS" });
    }

    // ---------------------------------------------------------------- payment callbacks

    private PaymentController NewPaymentController()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["FrontendUrl"] = FrontendUrl })
            .Build();

        return new PaymentController(Substitute.For<IPaymentService>(), Substitute.For<IPublishEndpoint>(),
            config, _uow, Substitute.For<IBackgroundJobClient>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
    }

    private static IFormCollection Form(params (string Key, string Value)[] fields) =>
        new FormCollection(fields.ToDictionary(f => f.Key, f => new StringValues(f.Value)));

    private static string RedirectHtml(IActionResult result) =>
        Assert.IsType<ContentResult>(result).Content ?? string.Empty;

    [Fact]
    public async Task Success_callback_redirect_contains_no_login_token()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("Data Source=:memory:").Options);
        var controller = NewPaymentController();

        var html = RedirectHtml(await controller.PaymentSuccess(
            new SSLCommerzPaymentCallbackResponse { TransactionId = TranId },
            Substitute.For<IPublishEndpoint>(), db));

        Assert.Contains($"{FrontendUrl}/payment-result?status=success'", html);
        Assert.DoesNotContain("token", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Fail_callback_redirect_contains_no_login_token()
    {
        var html = RedirectHtml(await NewPaymentController()
            .PaymentFailed(Form(("tran_id", TranId), ("error", "card declined"))));

        Assert.Contains("status=failed&reason=card%20declined'", html);
        Assert.DoesNotContain("token", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Cancel_callback_redirect_contains_no_login_token()
    {
        var html = RedirectHtml(await NewPaymentController().PaymentCancelled(Form(("tran_id", TranId))));

        Assert.Contains($"{FrontendUrl}/payment-result?status=cancelled'", html);
        Assert.DoesNotContain("token", html, StringComparison.OrdinalIgnoreCase);
    }

    // ---------------------------------------------------------------- voucher download

    private ReportController NewReportController(string callerId, params string[] roles)
    {
        var userManager = Substitute.For<UserManager<AppUser>>(
            Substitute.For<IUserStore<AppUser>>(), null, null, null, null, null, null, null, null);
        userManager.FindByIdAsync(OwnerId).Returns(new AppUser { Id = OwnerId, DisplayName = "Owner" });

        var voucher = Substitute.For<IVoucherGeneratorService>();
        voucher.GenerateVoucherStream(Arg.Any<AppUser>(), Arg.Any<PaymentTransaction>())
            .Returns(_ => new MemoryStream([1, 2, 3]));

        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, callerId) };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

        return new ReportController(voucher, _uow, userManager)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) }
            }
        };
    }

    [Fact]
    public async Task Owner_can_download_their_voucher()
    {
        var result = await NewReportController(OwnerId).DownloadPaymentVoucher(TranId);

        Assert.IsType<FileStreamResult>(result);
    }

    [Fact]
    public async Task Another_member_cannot_download_someone_elses_voucher()
    {
        var result = await NewReportController("stranger-id", "Member").DownloadPaymentVoucher(TranId);

        Assert.IsType<ForbidResult>(result);
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Moderator")]
    public async Task Staff_can_download_any_voucher(string role)
    {
        var result = await NewReportController("staff-id", role).DownloadPaymentVoucher(TranId);

        Assert.IsType<FileStreamResult>(result);
    }

    [Theory]
    [InlineData("PENDING")]
    [InlineData("FAILED")]
    [InlineData("CANCELLED")]
    [InlineData("REFUNDED")]
    [InlineData("FRAUD_ATTEMPT")]
    public async Task No_voucher_for_a_payment_that_was_not_successful(string status)
    {
        _payments.GetByTranIdAsync(TranId)
            .Returns(new PaymentTransaction { TranId = TranId, UserId = OwnerId, Status = status });

        var result = await NewReportController(OwnerId).DownloadPaymentVoucher(TranId);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Stranger_gets_403_not_the_status_of_someone_elses_failed_payment()
    {
        _payments.GetByTranIdAsync(TranId)
            .Returns(new PaymentTransaction { TranId = TranId, UserId = OwnerId, Status = "FAILED" });

        var result = await NewReportController("stranger-id").DownloadPaymentVoucher(TranId);

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public void Voucher_endpoint_requires_login()
    {
        Assert.NotEmpty(typeof(ReportController).GetCustomAttributes(
            typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), inherit: true));
    }
}
