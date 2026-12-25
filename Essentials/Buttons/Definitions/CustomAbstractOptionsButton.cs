using System;
using Il2CppMonomiPark.SlimeRancher.Options;
using Starlight.Enums;

namespace Starlight.Buttons.Definitions;
public abstract class CustomAbstractOptionsButton
{
    public OptionsButtonType Type = OptionsButtonType.OptionsUI;
    internal static List<string> UsedIds = new ();
    public int InsertIndex;
    
    public Func<bool> Visible;

    /// <summary>
    /// The value to show, for a setting that can change outside the menu too
    /// </summary>
    /// <remarks> The number for a slider, the index for a row of values </remarks>
    public Func<int> Current;

    /// <summary>
    /// Whether a row is only shown its value, which isn't a change
    /// </summary>
    internal bool Refreshing;

    private OptionsItemDefinition _definition;
    protected virtual OptionsItemDefinition GenerateOptionsItemDefinition()
    {
        return null;
    }

    internal CustomAbstractOptionsButton()
    {
        
    }
    internal OptionsItemDefinition GetOptionsItemDef()
    {
        if (_definition != null) return _definition;
        try
        {
            _definition = GenerateOptionsItemDefinition();
            return _definition;
        } catch (Exception e) {LogError(e);}

        return null;
    }
}