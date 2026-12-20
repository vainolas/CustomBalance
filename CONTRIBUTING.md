# Contributing

Create a branch from `main` for each change, one feature per pull request. Shared scripts (compiled by the server and the
client half) stay in `mods/custombalance/`, server-only scripts in `mods/custombalance/Server/`, client-only code in
`mods/custombalance/Client/`; `Client/` and `Server/` never reference each other. Tuning values live in `BalanceData.cs`.
If a setting changes its behavior, update its section in `mods/custombalance/README.md`.

Build the package locally and verify gameplay changes in a LocalExile test installation. Check affected settings both
enabled and disabled, and that `/mod_reload custombalance` and `/mod_disable custombalance` leave no
`an unloaded mod is still in memory` line in the log. Open a pull request against `main` with the test results and wait
for **Validate Custom Balance** to pass before merging.

Bump `version` in `mods/custombalance/mod.json` (`<major>.<minor>.<patch>`) in every change to the mod, then run
`./scripts/Validate.ps1 -Write` to update `mods.json`. Use English Conventional Commit messages scoped by the mod's id,
such as `fix(custombalance): preserve the scarab tooltip when disabled`. For a release, build the package and attach its
ZIP and SHA-256 file to a GitHub release tagged `custombalance-v<version>`.

The repository and release packages contain mod files only. Keep game files, client tables, `stat_descriptions.txt`,
saves, private configuration, credentials, logs, and build output (`.dll`, `.pdb`, `.zip`) out of commits.
