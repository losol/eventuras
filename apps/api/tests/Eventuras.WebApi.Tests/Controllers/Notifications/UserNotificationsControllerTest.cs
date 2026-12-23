using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Services;
using Eventuras.TestAbstractions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Eventuras.WebApi.Tests.Controllers.Notifications;

public class UserNotificationsControllerTest : IClassFixture<CustomWebApiApplicationFactory<Program>>, IDisposable
{
    private readonly CustomWebApiApplicationFactory<Program> _factory;

    public UserNotificationsControllerTest(CustomWebApiApplicationFactory<Program> factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        Cleanup();
    }

    public void Dispose() => Cleanup();

    private void Cleanup()
    {
        using var scope = _factory.Services.NewTestScope();
        scope.Db.NotificationRecipients.Clean();
        scope.Db.Notifications.Clean();
        scope.Db.BusinessEvents.Clean();
        scope.Db.SaveChanges();
    }

    // --- send e-mail ---

    [Fact]
    public async Task Should_Require_Auth_To_Send_Email_To_User()
    {
        var response = await _factory.CreateClient().PostAsync("/v3/notifications/email",
            new { subject = "Hello", bodyMarkdown = "Hello there, user", userId = Guid.NewGuid() });
        response.CheckUnauthorized();
    }

    [Fact]
    public async Task Should_Forbid_Non_Admin_To_Send_Email_To_User()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var user = await scope.CreateUserAsync();
        using var member = await scope.CreateOrganizationMemberAsync(user.Entity, org.Entity);

        var response = await _factory.CreateClient().AuthenticatedAs(user.Entity).PostAsync(
            "/v3/notifications/email",
            new { subject = "Hello", bodyMarkdown = "Hello there, user", userId = user.Entity.Id },
            org.Entity.OrganizationId);
        response.CheckForbidden();
    }

    [Theory]
    [InlineData(Roles.Admin)]
    [InlineData(Roles.SystemAdmin)]
    public async Task Should_Send_Email_To_Org_Member_By_User_Id(string role)
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var admin = await scope.CreateUserAsync();
        using var adminMember = await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity);
        using var user = await scope.CreateUserAsync();
        using var member = await scope.CreateOrganizationMemberAsync(user.Entity, org.Entity);

        var response = await _factory.CreateClient().AuthenticatedAs(admin.Entity, role).PostAsync(
            "/v3/notifications/email",
            new { subject = "Your course", bodyMarkdown = "Secret body text here", userId = user.Entity.Id },
            org.Entity.OrganizationId);

        var json = await response.CheckOk().AsTokenAsync();
        var notificationId = json.GetProperty("notificationId").GetInt32();

        var notification = await LoadNotificationAsync(notificationId);
        Assert.IsType<EmailNotification>(notification);
        Assert.Equal(org.Entity.OrganizationId, notification.OrganizationId);
        Assert.Equal(admin.Entity.Id, notification.CreatedByUserId);
        var recipient = Assert.Single(notification.Recipients);
        Assert.Equal(user.Entity.Id, recipient.RecipientUserId);
        Assert.Equal(user.Entity.Email, recipient.RecipientIdentifier);

        var evt = await SingleUserEventAsync(user.Entity.Id);
        Assert.Equal("user.notification.email.sent", evt.EventType);
        Assert.Equal("E-mail sent: Your course", evt.Message);
        Assert.DoesNotContain("Secret", evt.Message);
        Assert.Equal(org.Entity.Uuid, evt.OrganizationUuid);
        Assert.Equal(admin.Entity.Id, evt.ActorUserUuid);
    }

    [Fact]
    public async Task Should_Return_BadRequest_When_User_Has_No_Email()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var user = await scope.CreateUserAsync();
        using var member = await scope.CreateOrganizationMemberAsync(user.Entity, org.Entity);
        user.Entity.Email = null;
        await scope.Db.SaveChangesAsync();

        var sysadminClient = await SystemAdminClientAsync(scope);
        var response = await sysadminClient.PostAsync("/v3/notifications/email",
            new { subject = "Hello", bodyMarkdown = "Hello there, user", userId = user.Entity.Id },
            org.Entity.OrganizationId);

        response.CheckBadRequest();
        Assert.Contains("The user has no e-mail address.", await response.Content.ReadAsStringAsync());
        Assert.False(await AnyNotificationAsync());
    }

    [Fact]
    public async Task Should_Forbid_Sending_Email_To_User_Outside_Selected_Org()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var user = await scope.CreateUserAsync();
        using var member = await scope.CreateOrganizationMemberAsync(user.Entity, otherOrg.Entity);

        var sysadminClient = await SystemAdminClientAsync(scope);
        var response = await sysadminClient.PostAsync("/v3/notifications/email",
            new { subject = "Hello", bodyMarkdown = "Hello there, user", userId = user.Entity.Id },
            org.Entity.OrganizationId);

        response.CheckForbidden();
        Assert.False(await AnyNotificationAsync());
    }

    [Fact]
    public async Task Should_Forbid_Sending_Email_To_Unknown_User()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        var sysadminClient = await SystemAdminClientAsync(scope);
        var response = await sysadminClient.PostAsync("/v3/notifications/email",
            new { subject = "Hello", bodyMarkdown = "Hello there, user", userId = Guid.NewGuid() },
            org.Entity.OrganizationId);

        response.CheckForbidden();
    }

    [Fact]
    public async Task Should_Forbid_Org_Admin_Who_Is_Not_Member_Of_Selected_Org()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var admin = await scope.CreateUserAsync();
        using var adminMember = await scope.CreateOrganizationMemberAsync(admin.Entity, otherOrg.Entity);
        using var user = await scope.CreateUserAsync();
        using var member = await scope.CreateOrganizationMemberAsync(user.Entity, org.Entity);

        var response = await _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin).PostAsync(
            "/v3/notifications/email",
            new { subject = "Hello", bodyMarkdown = "Hello there, user", userId = user.Entity.Id },
            org.Entity.OrganizationId);

        response.CheckForbidden();
    }

    [Fact]
    public async Task Should_Return_BadRequest_When_UserId_Is_Combined_With_Recipients()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var user = await scope.CreateUserAsync();
        using var member = await scope.CreateOrganizationMemberAsync(user.Entity, org.Entity);

        var sysadminClient = await SystemAdminClientAsync(scope);
        var response = await sysadminClient.PostAsync("/v3/notifications/email",
            new
            {
                subject = "Hello",
                bodyMarkdown = "Hello there, user",
                userId = user.Entity.Id,
                recipients = new[] { "someone@example.com" }
            },
            org.Entity.OrganizationId);

        response.CheckBadRequest();
    }

    // --- send SMS ---

    [Fact]
    public async Task Should_Require_Auth_To_Send_Sms_To_User()
    {
        var response = await _factory.CreateClient().PostAsync("/v3/notifications/sms",
            new { message = "Hello there, user", userId = Guid.NewGuid() });
        response.CheckUnauthorized();
    }

    [Fact]
    public async Task Should_Send_Sms_To_User_With_Registration_In_Org()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var admin = await scope.CreateUserAsync();
        using var adminMember = await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity);
        using var user = await scope.CreateUserAsync(phone: "+4799999999");
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);

        var response = await _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin).PostAsync(
            "/v3/notifications/sms",
            new { message = "Your course starts at nine", userId = user.Entity.Id },
            org.Entity.OrganizationId);

        var json = await response.CheckOk().AsTokenAsync();
        var notification = await LoadNotificationAsync(json.GetProperty("notificationId").GetInt32());
        Assert.IsType<SmsNotification>(notification);
        Assert.Equal(org.Entity.OrganizationId, notification.OrganizationId);
        var recipient = Assert.Single(notification.Recipients);
        Assert.Equal(user.Entity.Id, recipient.RecipientUserId);
        Assert.Equal("+4799999999", recipient.RecipientIdentifier);

        var businessEvent = await SingleUserEventAsync(user.Entity.Id);
        Assert.Equal("user.notification.sms.sent", businessEvent.EventType);
        Assert.Equal("SMS sent", businessEvent.Message);
        Assert.Equal(org.Entity.Uuid, businessEvent.OrganizationUuid);
    }

    [Fact]
    public async Task Should_Return_BadRequest_When_User_Has_No_Phone()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var user = await scope.CreateUserAsync(phone: null);
        using var member = await scope.CreateOrganizationMemberAsync(user.Entity, org.Entity);

        var sysadminClient = await SystemAdminClientAsync(scope);
        var response = await sysadminClient.PostAsync("/v3/notifications/sms",
            new { message = "Hello there, user", userId = user.Entity.Id },
            org.Entity.OrganizationId);

        response.CheckBadRequest();
        Assert.Contains("The user has no phone number.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Should_Forbid_Sending_Sms_To_User_Outside_Selected_Org()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync(organization: otherOrg.Entity);
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);

        var sysadminClient = await SystemAdminClientAsync(scope);
        var response = await sysadminClient.PostAsync("/v3/notifications/sms",
            new { message = "Hello there, user", userId = user.Entity.Id },
            org.Entity.OrganizationId);

        response.CheckForbidden();
    }

    // --- history ---

    [Fact]
    public async Task Should_Require_Auth_To_List_User_Notifications()
    {
        var response = await _factory.CreateClient().GetAsync($"/v3/users/{Guid.NewGuid()}/notifications");
        response.CheckUnauthorized();
    }

    [Fact]
    public async Task Should_Forbid_Listing_Notifications_Of_User_Outside_Selected_Org()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var user = await scope.CreateUserAsync();
        using var member = await scope.CreateOrganizationMemberAsync(user.Entity, otherOrg.Entity);

        var sysadminClient = await SystemAdminClientAsync(scope);
        var response = await sysadminClient.GetAsync($"/v3/users/{user.Entity.Id}/notifications",
            new { orgId = org.Entity.OrganizationId });

        response.CheckForbidden();
    }

    [Fact]
    public async Task Should_List_Only_The_Users_Notifications_In_Selected_Org()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var admin = await scope.CreateUserAsync(givenName: "Ada", familyName: "Admin");
        using var adminMember = await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity);
        using var user = await scope.CreateUserAsync();
        using var member = await scope.CreateOrganizationMemberAsync(user.Entity, org.Entity);
        using var otherUser = await scope.CreateUserAsync();
        using var otherMember = await scope.CreateOrganizationMemberAsync(otherUser.Entity, org.Entity);

        // Noise: same user in another org, and another user in this org.
        using var otherOrgMail = await scope.CreateEmailNotificationAsync(organization: otherOrg.Entity,
            createdByUser: admin.Entity, recipientUsers: new[] { user.Entity });
        using var otherUserMail = await scope.CreateEmailNotificationAsync(organization: org.Entity,
            createdByUser: admin.Entity, recipientUsers: new[] { otherUser.Entity });

        var client = _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var longSms = new string('x', 100);
        (await client.PostAsync("/v3/notifications/email",
                new { subject = "Welcome aboard", bodyMarkdown = "Hello there, user", userId = user.Entity.Id },
                org.Entity.OrganizationId))
            .CheckOk();
        (await client.PostAsync("/v3/notifications/sms",
                new { message = longSms, userId = user.Entity.Id },
                org.Entity.OrganizationId))
            .CheckOk();

        var response = await client.GetAsync($"/v3/users/{user.Entity.Id}/notifications",
            new { orgId = org.Entity.OrganizationId, page = 1, count = 10 });

        var json = await response.CheckOk().AsTokenAsync();
        Assert.Equal(2, json.GetProperty("total").GetInt32());
        var items = json.GetProperty("data").EnumerateArray().ToArray();

        var sms = items.Single(i => i.GetProperty("type").GetString() == "Sms");
        Assert.Equal(new string('x', 80), sms.GetProperty("summary").GetString());
        Assert.Equal("Ada Admin", sms.GetProperty("sentByName").GetString());
        Assert.Contains(sms.GetProperty("status").GetString(), new[] { "Queued", "Sent", "Failed" });

        var email = items.Single(i => i.GetProperty("type").GetString() == "Email");
        Assert.Equal("Welcome aboard", email.GetProperty("summary").GetString());
        Assert.Equal(admin.Entity.Id, email.GetProperty("sentByUserId").GetGuid());
        Assert.False(email.TryGetProperty("message", out _));
    }

    // --- capabilities ---

    [Fact]
    public async Task Should_Require_Auth_For_Capabilities()
    {
        var response = await _factory.CreateClient().GetAsync("/v3/notifications/capabilities");
        response.CheckUnauthorized();
    }

    [Fact]
    public async Task Should_Forbid_Non_Admin_For_Capabilities()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        var response = await _factory.CreateClient().Authenticated().GetAsync("/v3/notifications/capabilities",
            new { orgId = org.Entity.OrganizationId });
        response.CheckForbidden();
    }

    [Fact]
    public async Task Should_Report_No_Capabilities_When_Nothing_Is_Configured()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        var sysadminClient = await SystemAdminClientAsync(scope);
        var response = await sysadminClient.GetAsync("/v3/notifications/capabilities",
            new { orgId = org.Entity.OrganizationId });

        var json = await response.CheckOk().AsTokenAsync();
        Assert.False(json.GetProperty("email").GetBoolean());
        Assert.False(json.GetProperty("sms").GetBoolean());
    }

    [Fact]
    public async Task Should_Report_Enabled_Senders_For_Selected_Org()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var admin = await scope.CreateUserAsync();
        using var adminMember = await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity);
        using var s1 = await scope.CreateOrganizationSettingAsync(org.Entity, "OrganizationTwilioSettings.From", "+4712345678");
        using var s2 = await scope.CreateOrganizationSettingAsync(org.Entity, "OrganizationTwilioSettings.Sid", "sid");
        using var s3 = await scope.CreateOrganizationSettingAsync(org.Entity, "OrganizationTwilioSettings.AuthToken", "token");
        using var s4 = await scope.CreateOrganizationSettingAsync(org.Entity, "OrganizationTwilioSettings.Enabled", "true");
        using var s5 = await scope.CreateOrganizationSettingAsync(org.Entity, "OrganizationSmtpSettings.Host", "localhost");
        using var s6 = await scope.CreateOrganizationSettingAsync(org.Entity, "OrganizationSmtpSettings.Port", "25");
        using var s7 = await scope.CreateOrganizationSettingAsync(org.Entity, "OrganizationSmtpSettings.FromAddress", "noreply@example.com");
        using var s8 = await scope.CreateOrganizationSettingAsync(org.Entity, "OrganizationSmtpSettings.Enabled", "true");

        var response = await _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin)
            .GetAsync("/v3/notifications/capabilities", new { orgId = org.Entity.OrganizationId });

        var json = await response.CheckOk().AsTokenAsync();
        Assert.True(json.GetProperty("email").GetBoolean());
        Assert.True(json.GetProperty("sms").GetBoolean());
    }

    // --- helpers ---

    // The sender must exist as a user, since notifications record who sent them.
    private async Task<HttpClient> SystemAdminClientAsync(TestServiceScope scope)
    {
        var sysadmin = await scope.CreateUserAsync();
        return _factory.CreateClient().AuthenticatedAs(sysadmin.Entity, Roles.SystemAdmin);
    }

    private async Task<Notification> LoadNotificationAsync(int notificationId)
    {
        using var scope = _factory.Services.NewTestScope();
        return await scope.Db.Notifications
            .AsNoTracking()
            .Include(n => n.Recipients)
            .SingleAsync(n => n.NotificationId == notificationId);
    }

    private async Task<bool> AnyNotificationAsync()
    {
        using var scope = _factory.Services.NewTestScope();
        return await scope.Db.Notifications.AnyAsync();
    }

    private async Task<BusinessEvent> SingleUserEventAsync(Guid userId)
    {
        using var scope = _factory.Services.NewTestScope();
        return await scope.Db.BusinessEvents
            .AsNoTracking()
            .SingleAsync(e => e.SubjectType == BusinessEventSubjects.UserType && e.SubjectUuid == userId);
    }
}
