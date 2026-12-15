using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Xml;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace NeftaCustomAdapter.Editor
{
    public class NeftaWindow : EditorWindow
    {
        private bool _isDebugLib;
        
        private string _error;
        private string _androidVersion;
        private string _iosVersion;
        private string _editorVersion;
        
        [MenuItem("Window/Nefta/Inspect", false, 200)]
        public static void ShowWindow()
        {
            GetWindow(typeof(NeftaWindow), false, "Nefta");
        }
        
        public void OnEnable()
        {
            _error = null;
            _iosVersion = GetIosVersions();
#if UNITY_2021_1_OR_NEWER
            _androidVersion = GetAndroidVersions();
#else
            _androidVersion = _iosVersion;
#endif
            _editorVersion = GetEditorVersion();
        }

        private void OnGUI()
        {
            if (_error != null)
            {
                EditorGUILayout.LabelField(_error, EditorStyles.helpBox);
                return;
            }
            
            if (_androidVersion == _iosVersion && _androidVersion == _editorVersion)
            {
                DrawVersion("Nefta SDK version", _androidVersion);
            }
            else
            {
                DrawVersion("Nefta SDK Android version", _androidVersion);
                EditorGUILayout.Space(5);
                DrawVersion("Nefta SDK iOS version", _iosVersion);
                EditorGUILayout.Space(5);
                DrawVersion("Nefta SDK Editor version", _editorVersion);
            }
            EditorGUILayout.Space(5);
        }

        [MenuItem("Window/Nefta/Delete nuid", false, 300)]
        private static void DeleteNuid()
        {
            PlayerPrefs.DeleteKey("nefta.core.user_id");
            PlayerPrefs.Save();
            Debug.Log("Deleted nuid");
        }
        
        private static void DrawVersion(string label, string version)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(label); 
            EditorGUILayout.LabelField(version, EditorStyles.boldLabel, GUILayout.Width(60)); 
            EditorGUILayout.EndHorizontal();
        }
        
#if UNITY_2021_1_OR_NEWER
        private string GetAndroidVersions()
        {
            var aarName = "NeftaPlugin-";
            var guids = AssetDatabase.FindAssets(aarName);
            if (guids.Length == 0)
            {
                _error = $"{aarName} AARs not found in project";
                return null;
            }
            var aarPath = AssetDatabase.GUIDToAssetPath(guids[0]);
            using ZipArchive aar = ZipFile.OpenRead(aarPath);
            ZipArchiveEntry manifestEntry = aar.GetEntry("AndroidManifest.xml");
            if (manifestEntry == null)
            {
                _error = "Nefta SDK AAR seems to be corrupted";
                return null;
            }
            using Stream manifestStream = manifestEntry.Open();
            XmlDocument manifest = new XmlDocument();
            manifest.Load(manifestStream);
            var root = manifest.DocumentElement;
            if (root == null)
            {
                _error = "Nefta SDK AAR seems to be corrupted";
                return null;
            }
            return root.Attributes["android:versionName"].Value;
        }
#endif
        
        private string GetIosVersions()
        {
            var guids = AssetDatabase.FindAssets("NeftaAdapter t:script");
            if (guids.Length == 0)
            {
                _error = "NeftaAdapter.m not found in project";
                return null;
            }
            var wrapperPath = AssetDatabase.GUIDToAssetPath(guids[0]);
            var pluginPath = Path.GetDirectoryName(wrapperPath);
            var xmlDoc = new XmlDocument();
            xmlDoc.Load(pluginPath + "/Plugins/iOS/NeftaSDK.xcframework/Info.plist");
            var dict = xmlDoc.ChildNodes[2].ChildNodes[0];
            for (var i = 0; i < dict.ChildNodes.Count; i++)
            {
                if (dict.ChildNodes[i].InnerText == "Version")
                {
                    return dict.ChildNodes[i + 1].InnerText;
                }
            }
            return null;
        }

        private string GetEditorVersion()
        {
            var dllPath = ResolveNeftaPluginPath();
            if (dllPath == null)
            {
                return null;
            }

            var versionInfo = FileVersionInfo.GetVersionInfo(dllPath);
            var version = versionInfo.FileVersion;
            var lastDotIndex = version.LastIndexOf('.');
            return lastDotIndex > 0 ? version.Substring(0, lastDotIndex) : version;
        }

        private string ResolveNeftaPluginPath()
        {
            var scriptPath = AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this));
            var editorDirectory = Path.GetDirectoryName(scriptPath);
            var adapterRoot = editorDirectory != null ? Path.GetDirectoryName(editorDirectory) : null;
            if (!string.IsNullOrEmpty(adapterRoot))
            {
                var besideScript = ToPhysicalPath(adapterRoot.Replace('\\', '/') + "/Plugins/NeftaPlugin.dll");
                if (File.Exists(besideScript))
                {
                    return besideScript;
                }
            }
            
            var guids = AssetDatabase.FindAssets("NeftaPlugin", new[] { "Assets", "Packages" });
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".dll"))
                {
                    continue;
                }

                var physicalPath = ToPhysicalPath(path);
                if (File.Exists(physicalPath))
                {
                    return physicalPath;
                }
            }

            return null;
        }

        private static string ToPhysicalPath(string assetPath)
        {
            assetPath = assetPath.Replace('\\', '/');
            var packageInfo = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(assetPath);
            if (packageInfo == null)
            {
                return Path.GetFullPath(assetPath);
            }

            var packageAssetPath = packageInfo.assetPath.Replace('\\', '/').TrimEnd('/');
            var relative = assetPath.StartsWith(packageAssetPath + "/") ? assetPath.Substring(packageAssetPath.Length + 1) : assetPath;
            return Path.Combine(packageInfo.resolvedPath, relative);
        }
    }
}