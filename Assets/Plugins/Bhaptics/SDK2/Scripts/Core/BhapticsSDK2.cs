using System;
using System.IO;
using UnityEngine;

namespace Bhaptics.SDK2
{
    public class BhapticsSDK2 : MonoBehaviour
    {
        private static BhapticsSDK2 instance;
        public static bool IsInitialized { get; private set; }
        public static string ConnectionStatus { get; private set; } = "Not started";

        [Header("Only for PC")]
        [SerializeField] private bool autoRunBhapticsPlayer = false;
        private bool autoRequestBluetoothPermission = false;
        private BhapticsSettings bhapticsSettings;
        private bool registrationAttempted;
        private bool registrationAccepted;
        private bool nativeFault;
        private float nextCheck;
        private float nextReconnect;
        private float nextLaunch;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(this);
                return;
            }
            instance = this;
            IsInitialized = false;
            DontDestroyOnLoad(gameObject);
            bhapticsSettings = BhapticsSettings.Instance;
            if (bhapticsSettings == null || string.IsNullOrWhiteSpace(bhapticsSettings.AppId) ||
                string.IsNullOrWhiteSpace(bhapticsSettings.ApiKey))
            {
                Report("App ID or API key is missing", true);
                return;
            }
            RefreshConnection();
        }

        private void Update()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (instance == this && !nativeFault && Time.realtimeSinceStartup >= nextCheck)
                RefreshConnection();
#endif
        }

        private void RefreshConnection()
        {
            nextCheck = Time.realtimeSinceStartup + 2f;
            if (nativeFault || bhapticsSettings == null ||
                string.IsNullOrWhiteSpace(bhapticsSettings.AppId) ||
                string.IsNullOrWhiteSpace(bhapticsSettings.ApiKey)) return;
            try
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                bool installed = bhaptics_library.isPlayerInstalled();
                bool running = bhaptics_library.isPlayerRunning();
                bool connected = bhaptics_library.wsIsConnected();
                if (!running && !connected)
                {
                    IsInitialized = false;
                    if (installed && autoRunBhapticsPlayer && Time.realtimeSinceStartup >= nextLaunch)
                    {
                        nextLaunch = Time.realtimeSinceStartup + 10f;
                        bhaptics_library.launchPlayer(true);
                    }
                    // Process detection is only diagnostic. Always allow the SDK
                    // to attempt a connection, including portable/new Player installs.
                }
                // Initialize() caches its first attempt. Reset only a disconnected
                // session before retrying; keep healthy connections untouched.
                if (registrationAttempted && (!connected || !registrationAccepted) && Time.realtimeSinceStartup >= nextReconnect)
                {
                    BhapticsLibrary.Destroy();
                    registrationAttempted = false;
                    registrationAccepted = false;
                }
                if (!registrationAttempted)
                {
                    registrationAttempted = true;
                    nextReconnect = Time.realtimeSinceStartup + 10f;
                    registrationAccepted = BhapticsLibrary.Initialize(bhapticsSettings.AppId,
                        bhapticsSettings.ApiKey, bhapticsSettings.DefaultDeploy,
                        autoRequestBluetoothPermission);
                    Debug.Log($"[bHaptics] App registration returned {registrationAccepted}; cached deployment v{bhapticsSettings.LastDeployVersion}", this);
                }
                bool available = BhapticsLibrary.IsBhapticsAvailableForce(false);
                connected = bhaptics_library.wsIsConnected();
                IsInitialized = registrationAccepted && available && connected;
                if (!IsInitialized)
                {
                    Report(!registrationAccepted
                        ? "App registration was rejected; check the linked App ID, API key and deployment"
                        : !running && !connected
                        ? $"Waiting for PC Player: installed={installed}, running={running}"
                        : $"Waiting for SDK connection: installed={installed}, running={running}, connected={connected}", true);
                    return;
                }
                nextReconnect = Time.realtimeSinceStartup + 10f;
#else
                if (!registrationAttempted)
                {
                    registrationAttempted = true;
                    registrationAccepted = BhapticsLibrary.Initialize(bhapticsSettings.AppId, bhapticsSettings.ApiKey,
                        bhapticsSettings.DefaultDeploy, autoRequestBluetoothPermission);
                }
                IsInitialized = registrationAccepted && BhapticsLibrary.IsBhapticsAvailableForce(autoRunBhapticsPlayer);
                if (!IsInitialized) { Report("SDK is not available", true); return; }
#endif
                var devices = BhapticsLibrary.GetDevices();
                int count = 0;
                string positions = "";
                foreach (var device in devices)
                {
                    if (!device.IsConnected) continue;
                    count++;
                    positions += (positions.Length == 0 ? "" : ", ") + device.Position;
                }
                Report(count == 0 ? "SDK connected, but no wearable devices are connected" :
                    $"Ready: {count} connected devices ({positions})", count == 0);
            }
            catch (Exception error) when (error is DllNotFoundException ||
                error is EntryPointNotFoundException || error is BadImageFormatException ||
                error is TypeInitializationException)
            {
                IsInitialized = false;
                nativeFault = true;
                Report("Native SDK failure: " + error.GetType().Name + ": " + error.Message, true);
            }
        }

        private void Report(string status, bool warning)
        {
            if (ConnectionStatus == status) return;
            ConnectionStatus = status;
            if (warning) Debug.LogWarning("[bHaptics] " + status, this);
            else Debug.Log("[bHaptics] " + status, this);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (instance != this || nativeFault) return;
            if (focused) nextCheck = 0f;
            else if (IsInitialized) BhapticsLibrary.OnApplicationPause();
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            CloseConnection();
            instance = null;
        }

        private void OnApplicationQuit()
        {
            if (instance == this) CloseConnection();
        }

        private void CloseConnection()
        {
            IsInitialized = false;
            if (!registrationAttempted || nativeFault) return;
            registrationAttempted = false;
                    registrationAccepted = false;
            try { BhapticsLibrary.Destroy(); }
            catch (Exception error) when (error is DllNotFoundException ||
                error is EntryPointNotFoundException || error is BadImageFormatException)
            { Debug.LogWarning("[bHaptics] Shutdown: " + error.GetType().Name, this); }
        }

#if UNITY_EDITOR
        public static string GetBhapticsFolderParentPath(bool localToAssetsFolder = false)
        {
            BhapticsSettings asset = ScriptableObject.CreateInstance<BhapticsSettings>();
            UnityEditor.MonoScript scriptAsset = UnityEditor.MonoScript.FromScriptableObject(asset);

            string scriptPath = UnityEditor.AssetDatabase.GetAssetPath(scriptAsset);

            FileInfo settingsScriptFileInfo = new FileInfo(scriptPath);

            string fullPath = settingsScriptFileInfo.Directory.Parent.Parent.FullName;

            if (localToAssetsFolder == false)
            {
                return fullPath;
            }

            DirectoryInfo assetsDirectoryInfo = new DirectoryInfo(Application.dataPath);
            string localPath = fullPath.Substring(assetsDirectoryInfo.Parent.FullName.Length + 1);
            return localPath;
        }

        public static string GetResourcePath(bool localToAssetsFolder = false)
        {
            string path = Path.Combine(GetBhapticsFolderParentPath(localToAssetsFolder), "Resources");

            if (Directory.Exists(path) == false)
            {
                Directory.CreateDirectory(path);

            }

            return path;
        }

        public static string GetScriptPath(bool localToAssetsFolder = false)
        {
            string path = Path.Combine(GetBhapticsFolderParentPath(localToAssetsFolder), "Scripts");

            if (Directory.Exists(path) == false)
            {
                Directory.CreateDirectory(path);

            }

            return path;
        }
#endif
    }
}

