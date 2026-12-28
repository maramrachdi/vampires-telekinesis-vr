namespace VampireTelekinesis
{
    /// <summary>Story progress. The numeric order is the order of play; GameManager only ever moves forward.</summary>
    public enum GameState
    {
        Introduction = 0,
        Exploration = 1,
        TelekinesisTutorial = 2,
        StoneDestruction = 3,
        KeyDiscovery = 4,
        KeyTransportation = 5,
        CastleUnlocking = 6,
        Victory = 7
    }
}
