#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace TimeMachine.Editor
{
    /// <summary>
    /// Post-processes the generated Gradle project for Android release builds:
    /// applies the local release keystore and removes the INTERNET permission
    /// so the game remains fully offline.
    /// </summary>
    public sealed class AndroidReleaseBuildPostprocessor : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 1000;

        private const string EnvironmentKeystore = "TM_ANDROID_KEYSTORE";
        private const string EnvironmentKeystorePass = "TM_ANDROID_KEYSTORE_PASS";
        private const string EnvironmentKeyAlias = "TM_ANDROID_KEYALIAS";
        private const string EnvironmentKeyAliasPass = "TM_ANDROID_KEYALIAS_PASS";

        private static readonly Regex InternetPermissionRegex = new Regex(
            @"\s*<uses-permission\b[^>]*\bandroid:name\s*=\s*[""']android\.permission\.INTERNET[""'][^>]*/?>",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private sealed class SigningConfig
        {
            public string StoreFile;
            public string StorePassword;
            public string KeyAlias;
            public string KeyPassword;
        }

        public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
        {
            string gradleRoot = Path.GetFullPath(Path.Combine(unityLibraryPath, ".."));

            RemoveInternetPermission(Path.Combine(gradleRoot, "unityLibrary", "src", "main", "AndroidManifest.xml"));
            RemoveInternetPermission(Path.Combine(gradleRoot, "launcher", "src", "main", "AndroidManifest.xml"));

            if (EditorUserBuildSettings.development)
            {
                Debug.Log("[ReleaseBuild] Development build detected: skipping release keystore signing; INTERNET permission removed.");
                return;
            }

            SigningConfig signing = LoadSigningConfig();

            string launcherBuildGradle = Path.Combine(gradleRoot, "launcher", "build.gradle");
            PatchLauncherBuildGradle(launcherBuildGradle, signing);

            Debug.Log($"[ReleaseBuild] Release signing applied (alias '{signing.KeyAlias}'), INTERNET permission removed.");
        }

        private static SigningConfig LoadSigningConfig()
        {
            var config = new SigningConfig
            {
                StoreFile = Environment.GetEnvironmentVariable(EnvironmentKeystore) ?? string.Empty,
                StorePassword = Environment.GetEnvironmentVariable(EnvironmentKeystorePass) ?? string.Empty,
                KeyAlias = Environment.GetEnvironmentVariable(EnvironmentKeyAlias) ?? string.Empty,
                KeyPassword = Environment.GetEnvironmentVariable(EnvironmentKeyAliasPass) ?? string.Empty
            };

            string configPath = ResolveKeystorePropertiesPath();
            if (File.Exists(configPath))
            {
                Dictionary<string, string> values = ParseProperties(configPath);
                if (string.IsNullOrEmpty(config.StoreFile)) config.StoreFile = GetValue(values, "storeFile");
                if (string.IsNullOrEmpty(config.StorePassword)) config.StorePassword = GetValue(values, "storePassword");
                if (string.IsNullOrEmpty(config.KeyAlias)) config.KeyAlias = GetValue(values, "keyAlias");
                if (string.IsNullOrEmpty(config.KeyPassword)) config.KeyPassword = GetValue(values, "keyPassword");

                if (!string.IsNullOrEmpty(config.StoreFile) && !Path.IsPathRooted(config.StoreFile))
                {
                    config.StoreFile = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(configPath), config.StoreFile));
                }
            }

            if (string.IsNullOrEmpty(config.StoreFile) ||
                string.IsNullOrEmpty(config.StorePassword) ||
                string.IsNullOrEmpty(config.KeyAlias) ||
                string.IsNullOrEmpty(config.KeyPassword))
            {
                throw new BuildFailedException(
                    $"[ReleaseBuild] Не найдены параметры release-keystore. Создайте '{ResolveKeystorePropertiesPath()}' " +
                    "или задайте переменные окружения TM_ANDROID_KEYSTORE, TM_ANDROID_KEYSTORE_PASS, " +
                    "TM_ANDROID_KEYALIAS, TM_ANDROID_KEYALIAS_PASS.");
            }

            if (!File.Exists(config.StoreFile))
            {
                throw new BuildFailedException($"[ReleaseBuild] Keystore не найден: {config.StoreFile}");
            }

            return config;
        }

        private static string ResolveKeystorePropertiesPath()
        {
            // Project: <root>/Game, keystore config: <root>/Keys/keystore.properties
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Keys", "keystore.properties"));
        }

        private static Dictionary<string, string> ParseProperties(string path)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string rawLine in File.ReadAllLines(path))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith("!", StringComparison.Ordinal))
                {
                    continue;
                }

                int separator = line.IndexOf('=');
                if (separator <= 0)
                {
                    separator = line.IndexOf(':');
                }
                if (separator <= 0)
                {
                    continue;
                }

                string key = line.Substring(0, separator).Trim();
                string value = line.Substring(separator + 1).Trim();
                result[key] = value;
            }
            return result;
        }

        private static string GetValue(Dictionary<string, string> values, string key)
        {
            return values.TryGetValue(key, out string value) ? value : string.Empty;
        }

        private static void PatchLauncherBuildGradle(string path, SigningConfig signing)
        {
            if (!File.Exists(path))
            {
                throw new BuildFailedException($"[ReleaseBuild] Не найден Gradle-файл: {path}");
            }

            string content = File.ReadAllText(path);
            const string androidMarker = "android {";
            int androidIndex = content.IndexOf(androidMarker, StringComparison.Ordinal);
            if (androidIndex < 0)
            {
                throw new BuildFailedException($"[ReleaseBuild] В {path} не найден блок android {{.");
            }

            const string debugSigning = "signingConfig signingConfigs.debug";
            int buildTypesIndex = content.IndexOf("buildTypes {", androidIndex, StringComparison.Ordinal);
            int releaseIndex = buildTypesIndex >= 0
                ? content.IndexOf("release {", buildTypesIndex, StringComparison.Ordinal)
                : -1;
            int releaseSigningIndex = releaseIndex >= 0
                ? content.IndexOf(debugSigning, releaseIndex, StringComparison.Ordinal)
                : -1;
            if (releaseSigningIndex < 0)
            {
                throw new BuildFailedException($"[ReleaseBuild] В {path} не найден release signingConfig для замены.");
            }

            content = content.Remove(releaseSigningIndex, debugSigning.Length)
                .Insert(releaseSigningIndex, "signingConfig signingConfigs.release");

            string signingBlock = "\n    signingConfigs {\n" +
                                  "        release {\n" +
                                  $"            storeFile file(\"{EscapeGroovyString(signing.StoreFile)}\")\n" +
                                  $"            storePassword \"{EscapeGroovyString(signing.StorePassword)}\"\n" +
                                  $"            keyAlias \"{EscapeGroovyString(signing.KeyAlias)}\"\n" +
                                  $"            keyPassword \"{EscapeGroovyString(signing.KeyPassword)}\"\n" +
                                  "        }\n" +
                                  "    }\n";

            content = content.Insert(androidIndex + androidMarker.Length, signingBlock);
            File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }

        private static string EscapeGroovyString(string value)
        {
            return value
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("$", "\\$");
        }

        private static void RemoveInternetPermission(string manifestPath)
        {
            if (!File.Exists(manifestPath))
            {
                return;
            }

            string content = File.ReadAllText(manifestPath);
            string patched = InternetPermissionRegex.Replace(content, string.Empty);
            if (!string.Equals(content, patched, StringComparison.Ordinal))
            {
                File.WriteAllText(manifestPath, patched, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                Debug.Log($"[ReleaseBuild] Удалено разрешение INTERNET из {manifestPath}");
            }
        }
    }
}
#endif
