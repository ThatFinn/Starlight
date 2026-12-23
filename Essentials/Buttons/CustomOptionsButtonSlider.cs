using System;
using System.Linq;
using Il2CppMonomiPark.SlimeRancher.Options;
using Starlight.Buttons.Definitions;
using Starlight.Enums;
using Starlight.Managers;
using UnityEngine.Localization;

namespace Starlight.Buttons;

/// <summary>
/// A row for a whole number between a minimum and a maximum, stepped with arrows.
/// </summary>
/// <remarks>
/// The game's rows are integer steppers,
/// a fractional setting is shown as a scaled whole number (150 for 1.5)
/// </remarks>
public class CustomOptionsButtonSlider : CustomAbstractOptionsButton
{
    public LocalizedString label;
    public LocalizedString detailsText;
    public bool applyImmediately = true;
    public bool requireConfirmation = false;
    public int defaultValue = 0;
    public int minValue = 0;
    public int maxValue = 100;
    public int stepSize = 1;
    public string saveid = null;

    /// <summary>
    /// Text shown for the value,
    /// with <c>{0}</c> where the number goes, like <c>{0}%</c>.
    /// Null shows the bare number.
    /// </summary>
    public string displayFormat = null;
    public Action<int> onModify;

    private static readonly Dictionary<string, LocalizedString> Texts = new();

    private int picked;

    protected override OptionsItemDefinition GenerateOptionsItemDefinition()
    {
        if (!string.IsNullOrWhiteSpace(saveid))
            StarlightOptionsButtonManager.InitializeValuesButton(Type, saveid, defaultValue);

        picked = defaultValue;

        var values = Enumerable.Range(0, Steps).Select(index => Text(ValueAt(index))).ToArray();

        var row = new CustomOptionsButtonValues(label, detailsText, IndexOf(Now()), applyImmediately, false, requireConfirmation, index => Changed(ValueAt(index)), values)
        {
            Type        = Type,
            InsertIndex = InsertIndex,
            Visible     = () => Visible == null || Visible(),
            Current     = () => IndexOf(Now()),
        };

        return row.GetOptionsItemDef();
    }

    private int StepSize => Math.Max(1, stepSize);

    private int Steps => (Math.Max(maxValue, minValue) - minValue) / StepSize + 1;

    private int ValueAt(int index) => minValue + index * StepSize;

    private int IndexOf(int value) => Math.Clamp(Mathf.RoundToInt((value - minValue) / (float)StepSize), 0, Steps - 1);

    private int Now()
    {
        if (Current != null) return Current();

        return string.IsNullOrWhiteSpace(saveid) ? picked : StarlightOptionsButtonManager.GetValuesButton(Type, saveid, defaultValue);
    }

    private void Changed(int value)
    {
        picked = value;

        if (!string.IsNullOrWhiteSpace(saveid))
            StarlightOptionsButtonManager.SetValuesButton(Type, saveid, value);

        try { onModify?.Invoke(value); }
        catch (Exception e) { LogError(e); }
    }

    private LocalizedString Text(int value)
    {
        var text = string.IsNullOrWhiteSpace(displayFormat) ? value.ToString() : displayFormat.Replace("{0}", value.ToString());

        if (!Texts.TryGetValue(text, out var found))
            Texts[text] = found = AddTranslation(text, "starlight.slider." + Texts.Count, "UI");

        return found;
    }

    public CustomOptionsButtonSlider(LocalizedString label, LocalizedString detailsText, int defaultValue, int minValue, int maxValue, int stepSize, string displayFormat, Action<int> onModify)
    {
        this.label = label;
        this.detailsText = detailsText;
        this.defaultValue = defaultValue;
        this.minValue = minValue;
        this.maxValue = maxValue;
        this.stepSize = stepSize;
        this.displayFormat = displayFormat;
        this.onModify = onModify;
    }

    public CustomOptionsButtonSlider(LocalizedString label, LocalizedString detailsText, string saveid, int defaultValue, int minValue, int maxValue, int stepSize,
        string displayFormat, bool applyImmediately, bool requireConfirmation, Action<int> onModify, OptionsButtonType type)
    {
        this.saveid = saveid;
        this.label = label;
        this.detailsText = detailsText;
        this.defaultValue = defaultValue;
        this.minValue = minValue;
        this.maxValue = maxValue;
        this.stepSize = stepSize;
        this.displayFormat = displayFormat;
        this.applyImmediately = applyImmediately;
        this.requireConfirmation = requireConfirmation;
        this.onModify = onModify;
        this.Type = type;
    }
}