namespace RelicPoolReset.Core;

/// <summary>
/// Which end of the grab bag a pull came from. Rewards and chests take from the front;
/// shops take from the back.
/// </summary>
internal enum RelicPullKind
{
    Front,
    Back,
}
