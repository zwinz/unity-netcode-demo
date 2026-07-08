namespace NetcodeDemo.Core
{
    /// <summary>High-level session state, replicated from the server to all clients.</summary>
    public enum GameState
    {
        Booting = 0,
        Lobby = 1,
        InGame = 2,
        GameOver = 3
    }
}
