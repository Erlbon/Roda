// Roda addition (new file, 25 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
namespace Roda.Common
{
    public static class AdministratorScript
    {
        /// <summary>Stands first in every PowerShell script that Roda runs with administrator rights. PowerShell looks for a
        /// command in the folders of PATH before it loads the module that has it, and the user's PATH and PSModulePath can name
        /// folders the user can write to: a file there named as one of the commands would run as administrator.</summary>
        public const string OnlyWindowsCommands = @"$env:PATH = [Environment]::SystemDirectory; $env:PSModulePath = $PSHOME + '\Modules'; ";
    }
}
