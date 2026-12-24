using System.Text.Json.Nodes;
using DocumentRecords.Core.Models;
using DocumentRecords.Core.Services;

namespace DocumentRecords.Tests;

public class WhatsAppAlertPlannerTests
{
    private static readonly DateOnly Today = new(2026, 12, 7);

    private static DocumentRecord Doc(int id, int daysLeft, int window = 180) => new()
    {
        Id = id, Type = DocumentType.Passport, Country = "Pakistan", HolderName = "Bilal",
        DocumentNumber = "AB123", ExpiryDate = Today.AddDays(daysLeft), ReminderDays = window
    };

    private static IReadOnlyList<WhatsAppAlert> Plan(IEnumerable<DocumentRecord> docs, HashSet<string>? sent = null, bool extra = true) =>
        WhatsAppAlertPlanner.Plan(docs, Today, sent ?? [], extra);

    [Fact]
    public void Nothing_before_the_warning_window() => Assert.Empty(Plan([Doc(1, 181)]));

    [Fact]
    public void Window_reached_sends_once()
    {
        var doc = Doc(1, 180);
        var first = Assert.Single(Plan([doc]));
        Assert.Equal(WhatsAppAlertStage.Window, first.Stage);
        Assert.Empty(Plan([doc], [first.Key]));
    }

    [Theory]
    [InlineData(30, WhatsAppAlertStage.Days30)]
    [InlineData(7, WhatsAppAlertStage.Days7)]
    [InlineData(0, WhatsAppAlertStage.Days7)]
    [InlineData(-1, WhatsAppAlertStage.Expired)]
    public void Most_urgent_stage_wins_and_covers_earlier_ones(int daysLeft, WhatsAppAlertStage stage)
    {
        var alert = Assert.Single(Plan([Doc(1, daysLeft)]));
        Assert.Equal(stage, alert.Stage);
        Assert.Contains(WhatsAppAlertPlanner.KeyFor(alert.Document, WhatsAppAlertStage.Window), alert.AlsoCovers);
    }

    [Fact]
    public void Later_stage_still_sends_after_window_alert()
    {
        var doc = Doc(1, 30);
        var sent = new HashSet<string> { WhatsAppAlertPlanner.KeyFor(doc, WhatsAppAlertStage.Window) };
        Assert.Equal(WhatsAppAlertStage.Days30, Assert.Single(Plan([doc], sent)).Stage);
    }

    [Fact]
    public void Extra_reminders_off_means_window_and_expiry_only()
    {
        Assert.Equal(WhatsAppAlertStage.Window, Assert.Single(Plan([Doc(1, 5)], extra: false)).Stage);
        Assert.Equal(WhatsAppAlertStage.Expired, Assert.Single(Plan([Doc(1, -3)], extra: false)).Stage);
    }

    [Fact]
    public void Renewal_starts_alerts_over()
    {
        var doc = Doc(1, 10);
        var sent = Plan([doc]).Select(a => a.Key).ToHashSet();
        doc.ExpiryDate = Today.AddDays(170);
        Assert.Single(Plan([doc], sent));
    }

    [Fact]
    public void Snoozed_and_no_expiry_are_skipped()
    {
        var snoozed = Doc(1, 10); snoozed.SnoozedUntil = Today.AddDays(3);
        var none = Doc(2, 0); none.ExpiryDate = null;
        Assert.Empty(Plan([snoozed, none]));
    }

    [Fact]
    public void Template_values_fill_five_variables()
    {
        var values = Assert.Single(Plan([Doc(1, 45)])).TemplateValues(Today);
        Assert.Equal(["Passport", "AB123", "Bilal", "21 Jan 2027", "45 days left"], values);
    }

    [Theory]
    [InlineData("+49 151 2345678", "491512345678")]
    [InlineData("0092-300-1234567", "923001234567")]
    public void Phone_is_normalised(string input, string expected) =>
        Assert.Equal(expected, WhatsAppAlertPlanner.NormalizePhone(input));

    [Fact]
    public void Request_body_matches_cloud_api()
    {
        var body = WhatsAppClient.TemplateBody("49151", "document_expiry_alert", "en", ["a", "b"]);
        Assert.Equal("template", body["type"]!.GetValue<string>());
        Assert.Equal("en", body["template"]!["language"]!["code"]!.GetValue<string>());
        Assert.Equal("b", body["template"]!["components"]![0]!["parameters"]![1]!["text"]!.GetValue<string>());
    }

    [Fact]
    public void Expired_token_error_is_explained()
    {
        var json = JsonNode.Parse("""{"error":{"message":"Error validating access token","code":190}}""");
        Assert.Contains("access token", WhatsAppClient.DescribeError(json, 401));
    }
}
