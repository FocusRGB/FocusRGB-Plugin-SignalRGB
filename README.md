# FocusRGB SignalRGB plugin

> See the [SignalRGB plugin guide](https://github.com/FocusRGB/FocusRGB/wiki/SignalRGB-plugin) for setup, requirements, and output status.

<img src="assets/logo-128.png" alt="FocusRGB logo" width="128">

This repository contains the optional SignalRGB output plugin for
[FocusRGB](https://github.com/FocusRGB/FocusRGB). It is independently buildable and consumes the
published `FocusRgb.PluginSdk` package; it is not a submodule and has no source dependency on the
FocusRGB checkout.

Version 1.0 provides:

- SignalRGB process and launcher discovery without pinning an installed version;
- a degraded, read-only catalog of installed bundled and downloaded effects;
- effect selection through SignalRGB's documented application URL while SignalRGB is already
  running; and
- honest `unsupported` results for layout catalog, selection, and export.

The plugin never starts SignalRGB implicitly. For `binding/apply`, successful effect submission
returns `unverified` because the plugin cannot read back visible lighting. Omitting the layout
preserves SignalRGB's current placements.

## Binding release

When SignalRGB is running, `binding/release` requests Solid Color black with breathing disabled
to turn off the lights. This silent launcher command was verified with **SignalRGB 2.5.86**.
The plugin returns `released` when it submits the request and `unavailable` if the
launcher is missing or fails to start. If SignalRGB is closed, it returns `nothing-to-release`.
Returning to a SignalRGB profile applies that profile's effect again.

## Leaving external output

With protocol 1.4, FocusRGB can call `plugin/deactivate` after any required binding release.
If SignalRGB is closed, the plugin returns `nothing-to-deactivate`. Otherwise it submits the
same black effect verified with **SignalRGB 2.5.86**. A missing launcher or launch failure
returns `unavailable` and skips the close request.

After submission the plugin asks SignalRGB to close gracefully and waits up to two seconds
for it to exit. It returns `deactivated` on exit or `still-running` if SignalRGB stays open,
for example in the system tray. In that case, close SignalRGB manually. The plugin cannot
confirm physical lighting changes and never forces termination. It stays ready for new
requests. If SignalRGB exited, reopen it before applying another SignalRGB profile.

## Build and test

`FocusRgb.PluginSdk` restores from nuget.org without repository credentials:

```powershell
dotnet restore FocusRGB-Plugin-SignalRGB.slnx
dotnet build FocusRGB-Plugin-SignalRGB.slnx -c Release --no-restore
dotnet test --solution FocusRGB-Plugin-SignalRGB.slnx -c Release --no-build
```

## Package permissions

The manifest declares the resources used by the plugin:

- `process.read` checks whether SignalRGB is already running;
- `filesystem.read` discovers the installed launcher and effect files; and
- `process.start` submits an application URL through the launcher only after the running-process
  check succeeds.

Provider research and developer utilities moved from the main repository are retained under
[`research/`](research/) for evidence and reproduction. They are not part of the release package.

## Releases and discovery

The repository uses the `focusrgb-plugin` GitHub topic so FocusRGB can discover it as an official
plugin. Each stable release publishes the installable zip, a standalone `focusrgb-plugin.json`
for listing metadata, and `SHA256SUMS` covering both files. Pull requests that change packaging
run the same assembly path and upload those three files as a dry-run artifact.


Assisted-by: OpenAI Codex
