namespace Everest.Interface;

/// <summary>What a hint along the bottom of a screen is for (#406): doing the chosen line, going
/// back, changing a setting; on a sheet over the climb, moving up and down it, using the chosen
/// thing, leaving one in a camp's store or taking one from it, closing the sheet; in the tent, going
/// out of it (#487).</summary>
public enum Hint
{
    Select,
    Back,
    Change,
    Choose,
    Use,
    LeaveTake,
    Close,
    Leave,
    ChooseInPack,
}
