using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DocumentRecords.Core.Services;

public sealed class WhatsAppException(string message) : Exception(message);

/// <summary>Sends template messages through the WhatsApp Business Cloud API (graph.facebook.com).</summary>
public sealed class WhatsAppClient(HttpClient http, string apiVersion, string phoneNumberId, string accessToken)
{
    public const string BaseUrl = "https://graph.facebook.com";

    public static JsonObject TemplateBody(string to, string template, string language, IReadOnlyList<string> values)
    {
        var body = new JsonObject
        {
            ["messaging_product"] = "whatsapp",
            ["recipient_type"] = "individual",
            ["to"] = to,
            ["type"] = "template",
            ["template"] = new JsonObject
            {
                ["name"] = template,
                ["language"] = new JsonObject { ["code"] = language }
            }
        };
        if (values.Count > 0)
        {
            var parameters = new JsonArray();
            foreach (var v in values)
                parameters.Add(new JsonObject { ["type"] = "text", ["text"] = v });
            body["template"]!["components"] = new JsonArray
            {
                new JsonObject { ["type"] = "body", ["parameters"] = parameters }
            };
        }
        return body;
    }

    /// <summary>Sends the template and returns Meta's message id. Throws WhatsAppException with Meta's error text.</summary>
    public async Task<string> SendTemplateAsync(string to, string template, string language,
        IReadOnlyList<string> values, CancellationToken ct = default)
    {
        var version = string.IsNullOrWhiteSpace(apiVersion) ? "v24.0" : apiVersion.Trim();
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"{BaseUrl}/{version}/{Uri.EscapeDataString(phoneNumberId.Trim())}/messages")
        {
            Content = JsonContent.Create(TemplateBody(to, template, language, values))
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken.Trim());

        HttpResponseMessage response;
        try { response = await http.SendAsync(request, ct); }
        catch (HttpRequestException ex) { throw new WhatsAppException("Could not reach WhatsApp: " + ex.Message); }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { throw new WhatsAppException("WhatsApp did not answer in time."); }

        using (response)
        {
            var text = await response.Content.ReadAsStringAsync(ct);
            JsonNode? json = null;
            try { json = JsonNode.Parse(text); } catch (JsonException) { }
            if (!response.IsSuccessStatusCode)
                throw new WhatsAppException(DescribeError(json, (int)response.StatusCode));
            return json?["messages"]?[0]?["id"]?.GetValue<string>() ?? "";
        }
    }

    public static string DescribeError(JsonNode? json, int status)
    {
        var error = json?["error"];
        var message = error?["error_data"]?["details"]?.GetValue<string>()
                      ?? error?["message"]?.GetValue<string>()
                      ?? $"HTTP {status}";
        var code = error?["code"]?.ToString();
        var hint = code switch
        {
            "190" => " The access token is invalid or expired: create a new one in Meta's app settings.",
            "132001" => " The template name or language does not exist or is not approved yet.",
            "132000" => " The template needs exactly 5 variables, {{1}} to {{5}}.",
            "131030" => " Add your number to the allowed recipient list on Meta's API Setup page (test numbers only).",
            "100" => " Check the phone number ID.",
            _ => ""
        };
        return (code is null ? message : $"{message} (code {code}).") + hint;
    }
}
