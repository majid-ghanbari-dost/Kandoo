using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Kandoo.App;

/// <summary>
/// PO 2026-12-30: the new operator's name and mobile number are mandatory before a pairing
/// code can be created. Both are sent to the Hub as soon as the code appears and are shown as
/// the device's label in the connected list.
/// </summary>
public partial class DevicesPage
{
    private Entry? _operatorName;
    private Entry? _operatorMobile;
    private bool _generating;
    private bool _settingCodeButton;

    private void AddOperatorNameField()
    {
        if (_operatorName is not null || RolePickerBorder.Parent is not Layout form)
        {
            return;
        }

        _operatorName = new Entry
        {
            Placeholder = "مثلاً علی رضایی",
            MaxLength = 25,
            HorizontalTextAlignment = TextAlignment.Start
        };
        _operatorMobile = new Entry
        {
            Placeholder = "۰۹۱۲۳۴۵۶۷۸۹",
            MaxLength = 11,
            Keyboard = Keyboard.Telephone,
            HorizontalTextAlignment = TextAlignment.Start
        };
        form.Children.Insert(0, new Label { Text = "نام کاربر جدید (الزامی)" });
        form.Children.Insert(1, _operatorName);
        form.Children.Insert(2, new Label { Text = "شمارهٔ موبایل کاربر (الزامی)" });
        form.Children.Insert(3, _operatorMobile);

        _operatorName.TextChanged += (_, _) => UpdateCodeButton();
        _operatorMobile.TextChanged += (_, _) => UpdateCodeButton();
        GeneratePairingCodeButton.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName != VisualElement.IsEnabledProperty.PropertyName || _settingCodeButton)
            {
                return;
            }

            // The page disables the button while it creates a code and enables it afterwards.
            _generating = !GeneratePairingCodeButton.IsEnabled;
            if (!_generating)
            {
                UpdateCodeButton();
            }
        };
        UpdateCodeButton();

        PairingCodeLabel.PropertyChanged += async (_, args) =>
        {
            if (args.PropertyName == Label.TextProperty.PropertyName)
            {
                await SendOperatorNameAsync();
            }
        };
    }

    private string OperatorName() => _operatorName?.Text?.Trim() ?? string.Empty;

    private string OperatorMobile() =>
        HubConnectionResolver.NormalizeAsciiDigits(_operatorMobile?.Text)?.Trim() ?? string.Empty;

    private void UpdateCodeButton()
    {
        var mobile = OperatorMobile();
        bool complete = OperatorName().Length > 0 &&
            mobile.Length == 11 &&
            mobile.StartsWith("09", StringComparison.Ordinal) &&
            mobile.All(char.IsAsciiDigit);

        _settingCodeButton = true;
        GeneratePairingCodeButton.IsEnabled = complete && !_generating;
        _settingCodeButton = false;
    }

    private async Task SendOperatorNameAsync()
    {
        var name = OperatorName();
        var grant = _latestGrant;
        var settings = _settings;
        if (name.Length == 0 || grant is null || settings is null)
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
                    ["name"] = $"{name} · {OperatorMobile()}"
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
