namespace VTT2TXT
{
    public readonly record struct FileDropResult(string DirectoryPath, IReadOnlySet<string> FileNames)
    {
        public static FileDropResult Empty =>
            new(string.Empty, new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        public bool HasDirectory => !string.IsNullOrWhiteSpace(DirectoryPath);

        public bool HasFiles => FileNames.Count > 0;
    }

    public static class FileDropResolver
    {
        public static FileDropResult Resolve(string[] droppedPaths)
        {
            return Resolve(droppedPaths, Directory.Exists, File.Exists);
        }

        public static FileDropResult Resolve(
            string[] droppedPaths,
            Func<string, bool> isDirectory,
            Func<string, bool> isFile)
        {
            if (IsEmptyDrop(droppedPaths))
            {
                return FileDropResult.Empty;
            }

            string targetDirectory = ResolvePrimaryDirectory(droppedPaths, isDirectory, isFile);
            if (string.IsNullOrEmpty(targetDirectory))
            {
                return FileDropResult.Empty;
            }

            var matchedFileNames = CollectFileNamesInDirectory(droppedPaths, targetDirectory, isFile);
            return new FileDropResult(targetDirectory, matchedFileNames);
        }

        private static bool IsEmptyDrop(string[] droppedPaths)
        {
            return droppedPaths == null || droppedPaths.Length == 0;
        }

        private static string ResolvePrimaryDirectory(
            string[] droppedPaths,
            Func<string, bool> isDirectory,
            Func<string, bool> isFile)
        {
            // Prefer the parent directory of the first dropped file so mixed file/folder drops still select files.
            string firstFileDir = FindFirstFileDirectory(droppedPaths, isFile);
            if (!string.IsNullOrEmpty(firstFileDir))
            {
                return firstFileDir;
            }

            return FindFirstDirectory(droppedPaths, isDirectory);
        }

        private static string FindFirstFileDirectory(string[] droppedPaths, Func<string, bool> isFile)
        {
            foreach (string rawPath in droppedPaths)
            {
                if (!IsExistingPath(rawPath, isFile))
                {
                    continue;
                }

                string parentDir = Path.GetDirectoryName(rawPath);
                if (!string.IsNullOrEmpty(parentDir))
                {
                    return NormalizeDirectoryPath(parentDir);
                }
            }

            return string.Empty;
        }

        private static string FindFirstDirectory(string[] droppedPaths, Func<string, bool> isDirectory)
        {
            foreach (string rawPath in droppedPaths)
            {
                if (IsExistingPath(rawPath, isDirectory))
                {
                    return NormalizeDirectoryPath(rawPath);
                }
            }

            return string.Empty;
        }

        private static HashSet<string> CollectFileNamesInDirectory(
            string[] droppedPaths,
            string normalizedTargetDir,
            Func<string, bool> isFile)
        {
            var fileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string rawPath in droppedPaths)
            {
                if (!IsSelectableFileInDirectory(rawPath, normalizedTargetDir, isFile))
                {
                    continue;
                }

                fileNames.Add(Path.GetFileName(rawPath));
            }

            return fileNames;
        }

        private static bool IsSelectableFileInDirectory(
            string rawPath,
            string normalizedTargetDir,
            Func<string, bool> isFile)
        {
            if (!IsExistingPath(rawPath, isFile))
            {
                return false;
            }

            string parentDir = Path.GetDirectoryName(rawPath);
            if (string.IsNullOrEmpty(parentDir))
            {
                return false;
            }

            return string.Equals(
                NormalizeDirectoryPath(parentDir),
                normalizedTargetDir,
                StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsExistingPath(string rawPath, Func<string, bool> existsCheck)
        {
            return !string.IsNullOrWhiteSpace(rawPath) && existsCheck(rawPath);
        }

        private static string NormalizeDirectoryPath(string directoryPath)
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(directoryPath));
        }
    }
}
