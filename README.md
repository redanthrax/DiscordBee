# DiscordBee

MusicBee plugin that updates your Discord status with the currently playing track

## Installation

DiscordBee 4.x ships as two parts:

- `mb_DiscordBee.dll` — the MusicBee plugin
- `DiscordBee\` — the helper process that talks to Discord

Copy `mb_DiscordBee.dll` and the `DiscordBee` folder into your MusicBee Plugins directory (usually `C:\Program Files (x86)\MusicBee\Plugins`). Release builds include a self-contained .NET host, so a separate .NET install is not required.

### Microsoft Store Version of MusicBee

If you are using the Store version of MusicBee please use the "Add Plugin" button in MusicBee -> Settings -> Plugins and select the latest release .zip. It may display an error message (something like "... initialise Method not found ..."), ignore it and restart MusicBee. The Plugin should be loaded now.

### Migration from v3.x to v4.x

Delete the old plugin files from `(x86)\MusicBee\Plugins` before installing 4.x:

- `mb_DiscordBee.dll`
- `mb_DiscordBee.dll.config`
- `DiscordRPC.dll`
- `Newtonsoft.Json.dll`

Then copy the new `mb_DiscordBee.dll` and `DiscordBee` folder. Custom settings are kept.

### Migration from v2.x to v3.x

If you have currently installed some version 2.x of this plugin please delete all the plugin files from the plugin directory `(x86)\MusicBee\Plugins` before installing version 3.x of the plugin. The files to be removed are:

- `mb_DiscordBee.dll`
- `mb_DiscordBee.dll.config`
- `DiscordRPC.dll`
- `Newtonsoft.Json.dll`

This will **not** remove any custom settings you have made.

#### Settings

The separators setting will be reset to default upon first start of version 3.x. This happens only one time and you can reset it to your previous setting immediately.

## Usage

After installing the plugin start MusicBee and your Discord status should be showing information about your current song.

The Discord API has a 15s rate limit, so it can take up to 15s for a status change to actually show in Discord.

## Configuration

![Settings](Screenshots/settings.png)

You can configure what is displayed in your profile by opening the plugin settings in MusicBee "Edit -> Preferences -> Plugins -> DiscordBee -> Configure".

The settings window is designed after the Discord profile view and has all elements editable with the default values preloaded. You can use all metadata fields that MusicBee provides in your custom strings. All valid metadata fields in square brackets will be replaced by the values of the currently playing song.

To see which fields are available press the "Placeholders" button and a window will open containing a table with all fields and their values for the current song.

You can also change which characters are treated as separators. Separator characters will be stripped in certain conditions e.g. a field is empty and the separator would be at the end.

If you are unhappy with your changes, you can always restore the defaults and save again.

Saving settings updates Discord immediately. Discord can still take up to 15 seconds to show the change because of its presence rate limit.

### Album art

Album art is on by default. DiscordBee matches the current artist and album on Deezer, then iTunes, and sends that public image to Discord. Track search is used only when the album lookup misses. No API key is required. If neither site has a match, Discord keeps the MusicBee icon.

Turn this off with "Show album art" in the plugin settings. Text-only mode also hides images.

When album art is on, DiscordBee sends the current artist, album, and track title to Deezer and, if needed, iTunes to find a cover. Those requests leave this PC. Discord then downloads the returned image URL.

### Buttons

DiscordBee can show up to two profile buttons. Each button has its own label and URL, and each one stays off until you enable it.

If you configure a custom button and would like to test it, you cannot click on the button yourself in the Discord client, this is per design and a limitation by Discord.
You can however use the browser version of Discord to test your button.

### Custom Discord App ID

You can use your own Discord "Application" with this plugin. This enables you to change the default pictures and the name above the presence (which defaults to "MusicBee").

If you want to use a custom App Id you have to create one. Got to https://discord.com/developers/applications/ and login using the account that the plugin is used with. Create a new application with a name of your choice using the button on the top right. After doing so you will get an overview of your new application, here you can copy your `Application ID`.

For your new Application to be useable with the plugin you need to upload one picture for each asset name: `logo`, `play`, `pause`, and `stop`. `logo` is the large image when album art is missing. The pictures shipped with the plugin are in [DiscordBee/Resources/Icons](DiscordBee/Resources/Icons/).

When you are done uploading the assets you can take your `Application ID` from the dashboard and insert it in the DiscordBee settings. Now DiscordBee will use your custom Name and assets.

## Screenshot  
  
![Small presence with album cover](Screenshots/small_presence_cover.png)

## Building

The solution has two projects:

- `Shim/DiscordBee.Shim.csproj` builds `mb_DiscordBee.dll` for .NET Framework 4.8
- `DiscordBee/DiscordBee.csproj` builds the .NET 10 WPF host

Build the shim in Release to publish the host next to the plugin:

```
dotnet build Shim/DiscordBee.Shim.csproj -c Release
```

Output lands in `bin/Release`: `mb_DiscordBee.dll` plus the `DiscordBee` host folder. Debug builds stay in `bin/Debug` unless you pass `-p:CopyToMusicBee=true`, which copies the plugin into MusicBee's Plugins folder.

Tag a release with `v4.1.0` to build `DiscordBee-Release.zip` and attach it to a GitHub Release. The zip contains the plugin DLL, the host folder, `LICENSE`, and this README.

See [CHANGELOG.md](CHANGELOG.md) for version notes.

## Contributing

Feel free to send pull requests or open issues. The project is a Visual Studio solution targeting .NET Framework 4.8 and .NET 10.

## Libraries and Assets used

- [Discord RPC Sharp](https://github.com/Lachee/discord-rpc-csharp)
- [MusicBee Logo](https://ru.wikipedia.org/wiki/%D0%A4%D0%B0%D0%B9%D0%BB:MusicBee_Logo.png)
