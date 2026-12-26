using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

namespace PaneKeys.Security;

/// <summary>
/// Tells whether a program sits where only administrators can change it. A program that starts as administrator
/// without a prompt has to: otherwise anything running as the user could replace it and gain those rights.
/// </summary>
public static class ProtectedFolder
{
    private const FileSystemRights ChangeRights =
        FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.Delete |
        FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions |
        FileSystemRights.TakeOwnership;

    // GENERIC_ALL and GENERIC_WRITE, which an entry can hold instead of the specific rights.
    private const int GenericChangeRights = 0x10000000 | 0x40000000;

    private static readonly HashSet<string> Trusted =
    [
        "S-1-5-18", // SYSTEM
        "S-1-5-32-544", // Administrators
        "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464" // TrustedInstaller
    ];

    /// <summary>
    /// True when the program is in its own folder under Program Files, and nobody but administrators can
    /// change that folder or anything in it. The folder's name is not enough: files moved there, instead of
    /// copied, can keep the permissions they had in the user's folder.
    /// </summary>
    public static bool Contains(string exePath)
    {
        string[] roots =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        ];
        string? root = roots.FirstOrDefault(candidate => IsInOwnFolderUnder(exePath, candidate));
        return root is not null && OnlyAdministratorsCanChange(exePath, root);
    }

    /// <summary>True when the file is at least one folder below the root.</summary>
    public static bool IsInOwnFolderUnder(string exePath, string root)
    {
        if (string.IsNullOrEmpty(root) || !Path.IsPathFullyQualified(exePath))
        {
            return false;
        }

        string prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar;
        string? folder = Path.GetDirectoryName(Path.GetFullPath(exePath));
        return folder is not null
            && folder.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && folder.Length > prefix.Length;
    }

    /// <summary>Checks the program's folder with everything in it, and each folder between it and the root.</summary>
    public static bool OnlyAdministratorsCanChange(string exePath, string root)
    {
        try
        {
            if (!File.Exists(exePath))
            {
                return false;
            }

            var folder = new FileInfo(exePath).Directory!;
            string stop = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
            for (DirectoryInfo? parent = folder;
                 parent is not null && !parent.FullName.Equals(stop, StringComparison.OrdinalIgnoreCase);
                 parent = parent.Parent)
            {
                if (!IsProtected(parent))
                {
                    return false;
                }
            }

            return ContentsAreProtected(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
            or System.Security.SecurityException)
        {
            // Unreadable permissions cannot be vouched for.
            return false;
        }
    }

    /// <summary>True when the owner and everyone allowed to change the item are administrators or Windows.</summary>
    public static bool IsProtected(FileSystemSecurity security)
    {
        // The owner can always change the permissions.
        if (security.GetOwner(typeof(SecurityIdentifier)) is not SecurityIdentifier owner || !Trusted.Contains(owner.Value))
        {
            return false;
        }

        return security.GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier))
            .Cast<FileSystemAccessRule>()
            .All(rule =>
                rule.AccessControlType == AccessControlType.Deny
                || rule.PropagationFlags.HasFlag(PropagationFlags.InheritOnly)
                || Trusted.Contains(rule.IdentityReference.Value)
                || ((int)rule.FileSystemRights & ((int)ChangeRights | GenericChangeRights)) == 0);
    }

    private static bool ContentsAreProtected(DirectoryInfo folder)
    {
        // Links are refused before they are followed, so this never leaves the folder.
        foreach (FileSystemInfo item in folder.EnumerateFileSystemInfos())
        {
            if (!IsProtected(item) || (item is DirectoryInfo child && !ContentsAreProtected(child)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsProtected(FileSystemInfo item)
    {
        if (item.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            return false;
        }

        const AccessControlSections Sections = AccessControlSections.Owner | AccessControlSections.Access;
        return IsProtected(item is DirectoryInfo folder
            ? folder.GetAccessControl(Sections)
            : ((FileInfo)item).GetAccessControl(Sections));
    }
}
