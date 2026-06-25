namespace TPD.Space.Core.Networking
{
    /// <summary>
    /// Lightweight session player info for UI display.
    /// </summary>
    public readonly struct SessionPlayerInfo
    {
        public SessionPlayerInfo(string displayName, bool isHost, string playerId)
        {
            DisplayName = displayName;
            IsHost = isHost;
            PlayerId = playerId;
        }

        public string DisplayName { get; }
        public bool IsHost { get; }
        public string PlayerId { get; }
    }
}
