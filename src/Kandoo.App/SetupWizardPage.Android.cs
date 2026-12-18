namespace Kandoo.App;

/// <summary>
/// PO 2026-12-18 (first Android test, screens 0 and 1): on a phone the three-step stepper
/// (circle + caption beside it, one row) is wider than the card, so step 3 left the screen and
/// step 2 was cut. On Android only, each step becomes a column (circle above its caption) inside
/// a three-equal-column grid, so the stepper always fits the width. Windows keeps the board's
/// one-row stepper. Done in code, once, when the handler exists; every named stepper element
/// (Step1Circle..Step3Caption) stays the same object, so SetStep paints it as before.
/// </summary>
public partial class SetupWizardPage
{
    private bool _compactStepperApplied;

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
#if ANDROID
        ApplyCompactStepper();
#endif
    }

#if ANDROID
    private void ApplyCompactStepper()
    {
        if (_compactStepperApplied)
        {
            return;
        }

        try
        {
            if (Step1Circle.Parent?.Parent is not HorizontalStackLayout stepper ||
                stepper.Parent is not Layout host)
            {
                return;
            }

            var steps = stepper.Children.OfType<HorizontalStackLayout>().ToList();
            if (steps.Count != 3)
            {
                return;
            }

            var grid = new Grid
            {
                ColumnSpacing = 6,
                HorizontalOptions = LayoutOptions.Fill
            };
            for (int i = 0; i < steps.Count; i++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            }

            for (int i = 0; i < steps.Count; i++)
            {
                var step = steps[i];
                var circle = (View)step.Children[0];
                var caption = (Label)step.Children[1];
                step.Clear();

                circle.HorizontalOptions = LayoutOptions.Center;
                caption.HorizontalOptions = LayoutOptions.Fill;
                caption.HorizontalTextAlignment = TextAlignment.Center;
                caption.FontSize = 12;
                caption.LineBreakMode = LineBreakMode.WordWrap;

                var column = new VerticalStackLayout
                {
                    Spacing = 4,
                    HorizontalOptions = LayoutOptions.Fill
                };
                column.Add(circle);
                column.Add(caption);
                grid.Add(column, i, 0);
            }

            int index = host.Children.IndexOf(stepper);
            if (index < 0)
            {
                return;
            }

            host.Children.RemoveAt(index);
            host.Children.Insert(index, grid);
            _compactStepperApplied = true;
        }
        catch (Exception exception)
        {
            // Layout shaping must never break the wizard.
            System.Diagnostics.Debug.WriteLine($"ApplyCompactStepper skipped: {exception.Message}");
        }
    }
#endif
}
