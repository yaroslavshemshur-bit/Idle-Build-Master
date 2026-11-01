using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace IBM.Editor
{
    public static class DeleteGameSaves
    {
        private const string MenuPath = "Tools/Idle Build Master/Delete All Saves";

        [MenuItem(MenuPath, true)]
        private static bool CanDelete() => !EditorApplication.isPlayingOrWillChangePlaymode
            && !EditorApplication.isCompiling && !BuildPipeline.isBuildingPlayer;

        [MenuItem(MenuPath)]
        private static void Delete()
        {
            if (!CanDelete()) return;
            var directory = Path.GetFullPath(Path.Combine(UnityEngine.Application.persistentDataPath, "saves"));
            if (!Directory.Exists(directory))
            {
                EditorUtility.DisplayDialog("Удаление сейвов", "Локальные сейвы отсутствуют.\n\n" + directory, "OK");
                return;
            }

            if (!EditorUtility.DisplayDialog("Удалить все сейвы?",
                "Будут безвозвратно удалены все локальные сейвы игры, резервные поколения и временные файлы.\n"
                + "Закройте отдельную запущенную сборку игры перед удалением.\n\n" + directory,
                "Удалить все", "Отмена")) return;

            try
            {
                // The store owns top-level files only. Never follow a redirected save directory.
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Папка сейвов является ссылкой. Удаление отменено.");

                var lockPath = Path.Combine(directory, "save-writer.lock");
                int deleted = 0;
                // Use the same exclusive lock as FileSaveStore before touching any save.
                using (new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                {
                    foreach (var file in Directory.GetFiles(directory, "*", SearchOption.TopDirectoryOnly))
                    {
                        if (string.Equals(file, lockPath, StringComparison.OrdinalIgnoreCase)) continue;
                        File.Delete(file);
                        deleted++;
                    }
                }
                File.Delete(lockPath);
                Debug.Log("Удалены локальные сейвы игры: " + deleted + " файлов. Папка: " + directory);
                EditorUtility.DisplayDialog("Удаление сейвов", "Все локальные сейвы и резервные копии удалены.\n"
                    + "Следующий запуск игры начнётся с нового профиля.\n\n" + directory, "OK");
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorUtility.DisplayDialog("Не удалось завершить удаление",
                    "Некоторые файлы могли остаться. Закройте игру и проверьте доступ к папке.\n\n"
                    + directory + "\n\n" + error.Message, "OK");
            }
        }
    }
}
