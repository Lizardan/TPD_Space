using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using UnityEngine;

namespace TPD.Space.Core
{
    /// <summary>
    /// Local player nickname stored in PlayerPrefs and synced to UGS Authentication.
    /// </summary>
    public static class PlayerProfile
    {
        private const string PrefsNickname = "Player.Nickname";
        private const string PrefsCharacterShape = "Player.CharacterShape";
        private const string DefaultNickname = "Пилот";
        private const int MaxNicknameLength = 16;

        public static string Nickname
        {
            get
            {
                var stored = PlayerPrefs.GetString(PrefsNickname, DefaultNickname);
                return Sanitize(string.IsNullOrWhiteSpace(stored) ? DefaultNickname : stored);
            }
            set => PlayerPrefs.SetString(PrefsNickname, Sanitize(value));
        }

        public static PlayerCharacterShape CharacterShape
        {
            get => (PlayerCharacterShape)PlayerPrefs.GetInt(PrefsCharacterShape, (int)PlayerCharacterShape.Cube);
            set => PlayerPrefs.SetInt(PrefsCharacterShape, (int)value);
        }

        /// <summary>
        /// Pushes the local nickname to Unity Authentication for MPS session sync.
        /// </summary>
        public static async Task SyncNicknameToAuthenticationAsync()
        {
            await Networking.NetworkBootstrap.EnsureInitializedAsync();

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                return;
            }

            try
            {
                await AuthenticationService.Instance.UpdatePlayerNameAsync(Nickname);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[PlayerProfile] Не удалось обновить никнейм: {exception.Message}");
            }
        }

        private static string Sanitize(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return DefaultNickname;
            }

            var trimmed = value.Trim();
            return trimmed.Length > MaxNicknameLength ? trimmed[..MaxNicknameLength] : trimmed;
        }
    }
}
