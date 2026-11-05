#if UNITY_ANDROID
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor.Android;
using UnityEditor.Build;

namespace IBM.Editor
{
    // CMake treats brackets in an absolute source glob as pattern syntax.
    // Enumerate the shipped files explicitly for project paths containing brackets.
    public sealed class AndroidCMakePathFix : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 1000;
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            if (path.IndexOfAny(new[] { '[', ']' }) < 0) return;
            var root = Path.Combine(path, "src", "main", "cpp");
            if (!Directory.Exists(root)) root = Path.Combine(path, "unityLibrary", "src", "main", "cpp");
            foreach (var module in new[] { "GameActivity", "FramePacing" })
                Rewrite(Path.Combine(root, module, "CMakeLists.txt"));
        }

        private static void Rewrite(string file)
        {
            if (!File.Exists(file)) return;
            const string glob = "file(GLOB_RECURSE UNITY_SOURCE_FILES $" + "{CMAKE_CURRENT_SOURCE_DIR} *.cpp *.h *.c)";
            var text = File.ReadAllText(file);
            if (!text.Contains(glob)) return;
            var directory = Path.GetDirectoryName(file);
            var sources = Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
                .Where(f => new[] { ".c", ".cpp", ".h" }.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .Select(f => Path.GetRelativePath(directory, f).Replace('\\', '/'))
                .OrderBy(f => f, StringComparer.Ordinal).ToArray();
            if (sources.Length == 0) throw new BuildFailedException("No generated Android native sources in " + directory);
            var replacement = new StringBuilder("set(UNITY_SOURCE_FILES");
            foreach (var source in sources)
                replacement.Append("\n    \"$").Append("{CMAKE_CURRENT_LIST_DIR}/")
                    .Append(source.Replace("\"", "\\\"").Replace(";", "\\;")).Append("\"");
            replacement.Append("\n)");
            File.WriteAllText(file, text.Replace(glob, replacement.ToString()), new UTF8Encoding(false));
        }
    }
}
#endif
