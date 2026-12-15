# Wallet API alignment

Open WalletAPIService.sln at the root. It contains seven Lambda projects, WalletServices, and seven directly referenced sibling library projects. The existing project references already used the sibling PlatformLibrary and PlatformProcessorLibrary checkouts; those references and package versions are preserved.

This directory is now one local Git repository. Original child Git metadata, nested service/library checkouts, child solutions, and project backup files are retained in _git_metadata_backup/alignment-*. Old history remains in the backup; it is not imported into the new root history. Backup folders are excluded from both Git and compilation. Both sibling libraries remain separate repositories.

Usage:
- .\build-all-lambdas.bat Release
- .\deploy-all-lambdas.bat development Release default

Build uses clean, restore, then a single-worker build. Deployment includes all seven Lambdas, reads their existing defaults, fingerprints local source across this root and both sibling libraries, and publishes/promotes the requested alias when the fingerprint changes. An initial Git commit is not required for deployment.

No builds, tests, or AWS deployments were performed. Project XML, reference paths, Lambda defaults existence, and Git exclusions were inspected only. The root GitHub remote is https://github.com/scanpay-io/PlatformWalletAPI.git.

Changed: eight Wallet .csproj files (backup/output exclusions), WalletAPIService.sln, build-all-lambdas.bat, deploy-all-lambdas.bat, .gitignore, and this document. Child .git/.gitmodules and obsolete nested copies/solutions were moved into the ignored backup.