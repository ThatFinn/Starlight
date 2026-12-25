namespace Starlight.Enums;

/// <summary>
/// What a button is to a controller
/// </summary>
public enum ControllerRole
{
    None=0,
    
    /// <summary>
    /// One page of a row that the triggers flip through
    /// </summary>
    Page=1,
    
    /// <summary>
    /// The page of a row that is shown
    /// </summary>
    ShownPage=2,
    
    /// <summary>
    /// Pressed by back or escape before the menu itself closes
    /// </summary>
    Back=3,
}