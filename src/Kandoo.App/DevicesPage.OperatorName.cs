namespace Kandoo.App;

/// <summary>
/// PO 2026-12-28 and 2026-12-30: the new user's name and mobile number are required before the
/// pairing code can be created. They are sent atomically with the pairing grant and persisted as
/// separate device fields by the Hub; the phone number is not folded into the display name.
/// </summary>
public partial class DevicesPage
{
    private Entry? _operatorName;
    private Entry? _operatorMobile;

    private string OperatorName => _operatorName?.Text?.Trim() ?? string.Empty;

    private string OperatorMobile => new string(HubConnectionResolver
        .NormalizeAsciiDigits(_operatorMobile?.Text)
        .Where(char.IsAsciiDigit)
        .ToArray());

    private bool OperatorIsComplete =>
        OperatorName.Length >= 2 && OperatorMobile.Length == 11 &&
        OperatorMobile.StartsWith("09", StringComparison.Ordinal);

    private void AddOperatorNameField()
    {
        if (_operatorName is not null || RolePickerBorder.Parent is not Layout form)
        {
            return;
        }

        _operatorName = new Entry
        {
            Placeholder = "مثلاً علی رضایی",
            // Name, separator and number must fit the Hub's 40-character label.
            MaxLength = 26,
            HorizontalTextAlignment = TextAlignment.Start
        };
        _operatorMobile = new Entry
        {
            Placeholder = "۰۹۱۲۳۴۵۶۷۸۹",
            MaxLength = 14,
            Keyboard = Keyboard.Telephone,
            HorizontalTextAlignment = TextAlignment.Start
        };
        form.Children.Insert(0, new Label { Text = "نام کاربر جدید (الزامی)" });
        form.Children.Insert(1, _operatorName);
        form.Children.Insert(2, new Label { Text = "شماره همراه کاربر (الزامی)" });
        form.Children.Insert(3, _operatorMobile);

        _operatorName.TextChanged += (_, _) => RefreshGenerateButton();
        _operatorMobile.TextChanged += (_, _) => RefreshGenerateButton();
        GeneratePairingCodeButton.PropertyChanged += (_, args) =>
        {
            // The page re-enables the button after creating a code; the rule still applies.
            if (args.PropertyName == VisualElement.IsEnabledProperty.PropertyName &&
                GeneratePairingCodeButton.IsEnabled && !OperatorIsComplete)
            {
                GeneratePairingCodeButton.IsEnabled = false;
            }
        };
        RefreshGenerateButton();

    }

    private void RefreshGenerateButton() => GeneratePairingCodeButton.IsEnabled = OperatorIsComplete;
}
