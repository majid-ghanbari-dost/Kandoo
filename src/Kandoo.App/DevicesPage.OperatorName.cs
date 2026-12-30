using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Kandoo.App;

/// <summary>
/// PO 2026-12-28: an optional name for the new phone's user, typed before the code is created.
/// It is sent to the Hub as soon as the code appears.
/// </summary>
public partial class DevicesPage
{
    private Entry? _operatorName;

    private void AddOperatorNameField()
    {
        if (_operatorName is not null || RolePickerBorder.Parent is not Layout form)
        {
            return;
        }

        _operatorName = new Entry
        {
            Placeholder = "مثلاً علی رضایی",
            MaxLength = 40,
            HorizontalTextAlignment = TextAlignment.Start
        };
        form.Children.Insert(0, new Label { Text = "نام کاربر جدید" });
        form.Children.Insert(1, _operatorName);

        PairingCodeLabel.PropertyChanged += async (_, args) =>
        {
            if (args.PropertyName == Label.TextProperty.PropertyName)
            {
                await SendOperatorNameAsync();
            }
        };
    }

    private async Task SendOperatorNameAsync()
    {
        var name = _operatorName?.Text?.Trim();
        var grant = _latestGrant;
        var settings = _settings;
        if (string.IsNullOrEmpty(name) || grant is null || settings is null)
        {
            return;
        }

        bool saved;
        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post, settings.BaseUrl.TrimEnd('/') + "/v1/pairing-grants/name")
            {
                Content = JsonContent.Create(new Dictionary<string, string>
                {
                    ["pairing_id"] = grant.PairingId,
                    ["name"] = name
                })
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.SessionToken);
            using var response = await _httpClient.SendAsync(request);
            saved = response.IsSuccessStatusCode;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            saved = false;
        }

        if (!saved)
        {
            StatusLabel.TextColor = StoreSidebarHelper.StatusReview;
            StatusLabel.Text = "کد ساخته شد، ولی نام کاربر ثبت نشد.";
        }
    }
}
