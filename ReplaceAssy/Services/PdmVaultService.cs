using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EPDM.Interop.epdm;
using ReplaceAssy.Models;

namespace ReplaceAssy.Services
{
    public sealed class PdmVaultService
    {
        public IReadOnlyList<PdmVaultView> GetVaultViews()
        {
            var vault = new EdmVault5();
            EdmViewInfo[] views = null;
            ((IEdmVault8)vault).GetVaultViews(out views, false);

            if (views == null || views.Length == 0)
            {
                return new List<PdmVaultView>();
            }

            return views
                .Where(v => !string.IsNullOrWhiteSpace(v.mbsVaultName))
                .Select(v => new PdmVaultView(v.mbsVaultName, v.mbsPath, v.mbLoggedIn != 0))
                .OrderBy(v => v.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        public string FindComponentInVault(string vaultName, string componentNumber, IntPtr ownerWindow)
        {
            string trimmed = componentNumber.Trim();
            bool hasExtension = trimmed.EndsWith(".sldasm", StringComparison.OrdinalIgnoreCase) ||
                                trimmed.EndsWith(".sldprt", StringComparison.OrdinalIgnoreCase);

            var vault = new EdmVault5();
            vault.LoginAuto(vaultName, ownerWindow.ToInt32());

            List<string> fileNamesToSearch = new List<string>();
            if (hasExtension)
            {
                fileNamesToSearch.Add(trimmed);
            }
            else
            {
                fileNamesToSearch.Add(trimmed + ".sldasm");
                fileNamesToSearch.Add(trimmed + ".sldprt");
            }

            foreach (string fileName in fileNamesToSearch)
            {
                IEdmSearch5 search = vault.CreateSearch();
                search.FindFiles = true;
                search.FindFolders = false;
                search.Recursive = true;
                search.FileName = fileName;

                IEdmSearchResult5 result = search.GetFirstResult();
                while (result != null)
                {
                    if (string.Equals(Path.GetFileName(result.Path), fileName, StringComparison.OrdinalIgnoreCase))
                    {
                        EnsureLocalCopy(vault, result.Path);
                        return result.Path;
                    }

                    result = search.GetNextResult();
                }
            }

            throw new FileNotFoundException("Component '" + trimmed + "' was not found in vault '" + vaultName + "'.");
        }

        public bool IsFileCheckedOut(string vaultName, string filePath, IntPtr ownerWindow)
        {
            IEdmFolder5 folder;
            IEdmFile5 file = GetVaultFile(vaultName, filePath, ownerWindow, out folder);
            return file.IsLocked;
        }

        public void CheckOutFile(string vaultName, string filePath, IntPtr ownerWindow)
        {
            IEdmFolder5 folder;
            IEdmFile5 file = GetVaultFile(vaultName, filePath, ownerWindow, out folder);
            if (file.IsLocked)
            {
                return;
            }

            file.LockFile(folder.ID, ownerWindow.ToInt32(), 0);
        }

        public void CheckInFile(string vaultName, string filePath, IntPtr ownerWindow)
        {
            IEdmFolder5 folder;
            IEdmFile5 file = GetVaultFile(vaultName, filePath, ownerWindow, out folder);
            if (!file.IsLocked)
            {
                return;
            }

            file.UnlockFile(ownerWindow.ToInt32(), "Checked in from ReplaceAssy", 0, null);
        }

        private static IEdmFile5 GetVaultFile(string vaultName, string filePath, IntPtr ownerWindow, out IEdmFolder5 folder)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("File path is required.", "filePath");
            }

            var vault = new EdmVault5();
            vault.LoginAuto(vaultName, ownerWindow.ToInt32());

            IEdmFile5 file = vault.GetFileFromPath(filePath, out folder);
            if (file == null || folder == null)
            {
                throw new FileNotFoundException("The active assembly is not in the selected PDM vault: " + filePath);
            }

            return file;
        }

        private static void EnsureLocalCopy(IEdmVault5 vault, string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return;
            }

            IEdmFolder5 folder;
            IEdmFile5 file = vault.GetFileFromPath(filePath, out folder);
            if (file == null || folder == null)
            {
                return;
            }

            object callback = null;
            object parentWindow = null;
            file.GetFileCopy(folder.ID, ref callback, ref parentWindow, 0, string.Empty);
        }
    }
}
