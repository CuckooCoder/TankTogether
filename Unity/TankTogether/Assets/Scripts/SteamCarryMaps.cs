using System;
using Steamworks.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TankTogether.Networking
{
    public sealed partial class SteamCarrySession
    {
        const string HomeScenePath = "Assets/Scenes/SteamFormalWhiteboxV1.unity";
        const string MapLobbyKey = "tt-map";
        const string WhiteboxMap = "whitebox";
        const string MuseumMap = "sky-museum";

        sealed class SceneTransfer
        {
            public string path, message, invite, saveRoot;
            public Lobby? room;
            public ulong retryRoom;
            public bool home, stretch;
        }

        static SceneTransfer pendingSceneTransfer;
        bool switchingScene, showCoopMapMenu;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSceneTransfer() => pendingSceneTransfer = null;

        string RoomMap => InSkyMuseum ? MuseumMap : WhiteboxMap;
        string RoomMapName => InSkyMuseum ? Ui("天空博物馆", "Sky Museum") : Ui("正式白盒", "Whitebox");
        static bool MuseumIsAvailable => SceneUtility.GetBuildIndexByScenePath(SkyMuseumScenePath) >= 0;

        static string GetLobbyMap(string map)
        {
            if (string.IsNullOrEmpty(map) || map == WhiteboxMap) return WhiteboxMap;
            if (map == MuseumMap) return MuseumMap;
            throw new InvalidOperationException("当前版本不支持该房间的地图。");
        }

        void ChooseCoopMap(string map)
        {
            if (!CanChooseMode) return;
            showCoopMapMenu = false;
            if (map == RoomMap) BeginCreateFlow();
            else SwitchScene(map == MuseumMap ? SkyMuseumScenePath : HomeScenePath);
        }

        void SwitchScene(string path, Lobby? room = null, bool home = false)
        {
            if (SceneUtility.GetBuildIndexByScenePath(path) < 0)
                throw new InvalidOperationException("当前版本未包含该地图。");
            if (SceneManager.LoadSceneAsync(path) == null)
                throw new InvalidOperationException("无法加载该地图。");

            pendingSceneTransfer = new SceneTransfer {
                path = path, room = room, home = home, stretch = stretchNetwork,
                message = status, invite = queuedInvite, retryRoom = reconnectRoom, saveRoot = SaveRoot
            };
            switchingScene = true;
            // The next scene owns this Steam membership before it opens the NGO connection.
            if (room.HasValue) lobby = null;
        }

        bool ResumeSceneTransfer()
        {
            var transfer = pendingSceneTransfer;
            if (transfer == null || transfer.path != gameObject.scene.path) return false;
            pendingSceneTransfer = null;
            stretchNetwork = transfer.stretch;
            queuedInvite = transfer.invite;
            reconnectRoom = transfer.retryRoom;
#if UNITY_EDITOR
            EditorSaveRoot = transfer.saveRoot;
#endif
            FreezeProxy();
            if (transfer.home)
            {
                InitializeSteam();
                status = transfer.message;
            }
            else if (transfer.room.HasValue)
            {
                BeginJoinFlow();
                lobby = transfer.room;
                roomInput = transfer.room.Value.Id.ToString();
                try { ConnectJoinedRoom(transfer.room.Value); }
                catch (Exception e) { JoinFailed(e); }
            }
            else BeginCreateFlow();
            return true;
        }
    }
}
