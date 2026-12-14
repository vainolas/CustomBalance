# Contributing

Create a branch from `main` for each change. Keep gameplay code in `src/CustomBalance` and tuning values in `BalanceData.cs`. If a setting changes its behavior, update the corresponding README section.

Build the package locally and verify gameplay changes in a LocalExile test installation. Check affected settings both enabled and disabled. Open a pull request against `main` with the test results and wait for **Validate Custom Balance** to pass before merging.

Use English Conventional Commit messages such as `fix: preserve the scarab tooltip when disabled`. For a release, update both manifests to the same version, build the package, and attach its ZIP and SHA-256 file to the matching GitHub release.

The repository and release packages contain mod files only. Keep game archives, saves, private configuration, credentials, and logs out of commits.
