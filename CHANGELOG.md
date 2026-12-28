# Changelog

## 4.0.0

- Run Discord presence in a separate `DiscordBee.Host.exe` process so a host failure stays out of MusicBee.
- Ship a self-contained win-x64 host. A separate .NET install is not required.
- Replace the WinForms settings panel with a WPF window that follows the Windows theme.
- Look up album art on Deezer, then iTunes, and send the public image URL to Discord.
- Keep existing `DiscordBee.settings` files from 3.x.

Install 4.x as `mb_DiscordBee.dll` plus the `DiscordBee` folder. Delete the old `DiscordBeeRPC.dll`, `Newtonsoft.Json.dll`, and `mb_DiscordBee.dll.config` files first.

## 3.1.0

Previous public release.
