using System;
using System.IO;

namespace IBM.Presentation
{
    // Explicit developer/test profile isolation; never deletes or migrates another profile.
    public static class LocalSaveLocation
    {
        public static string Resolve(string persistentDataPath)
        {
#if UNITY_EDITOR || DEBUG
            if (UnityEngine.Application.isEditor || UnityEngine.Debug.isDebugBuild)
            {
                var args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length; i++)
                    if (args[i] == "--ibm-save-directory")
                    {
                        if (i + 1 >= args.Length) throw new ArgumentException("--ibm-save-directory requires an absolute directory.");
                        return ValidateOverride(args[i + 1]);
                    }
                // The Editor smoke harness sets this in its process before Play, then clears it.
                string isolated = Environment.GetEnvironmentVariable("IBM_TEST_SAVE_DIRECTORY");
                if (!string.IsNullOrEmpty(isolated)) return ValidateOverride(isolated);
            }
#endif
            // November correction package: owner declined old-save compatibility; retain prior directories.
            return Path.Combine(persistentDataPath, "saves-power-review-nov09-v3");
        }

        public static string ValidateOverride(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || !Path.IsPathFullyQualified(value))
                throw new ArgumentException("Test save directory must be absolute.");
            string path = Path.GetFullPath(value);
            if (string.Equals(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                Path.GetPathRoot(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Test save directory cannot be a filesystem root.");
            return path;
        }
    }
}
