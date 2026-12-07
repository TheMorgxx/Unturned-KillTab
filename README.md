# KillTab — Unturned plugin (RocketMod)

Custom kill feed for Unturned: every death is shown in a UI panel and/or chat with colored names, faction tags, distance and assists.

## Features
- **PvP and PvE messages** from templates: `{Killer}`, `{Victim}`, `{Distance}`, `{Reason}`.
- **Readable death reasons** (bleeding, fall, zombie, vehicle, explosion, ...).
- **Colored names by rank** — default / VIP / elite, based on RocketMod permission groups.
- **VIP nametag effect** shown over the player after join.
- **Faction tags** next to names and **assists** in the kill line — picked up automatically if a faction / capture-points plugin is installed (reflection, no hard dependency).
- Output to a UI effect and/or chat (`SendToChat`).

## ⚠️ UI required
The kill feed panel uses a custom **UI effect (workshop mod) that is NOT included** — you need your own UI asset:
- `UiEffectId` (default **61337**) with a text element named **`KillText`**
- Optional VIP nametag: `VipNametagEffectId` (0 = off) with text elements `VipName_<SteamID>`

No UI asset? Set `SendToChat` to `true` — the kill feed is then shown in chat.

## Config (excerpt)
```xml
<UiEffectId>61337</UiEffectId>
<PvPMessage>{Killer} killed {Victim} ({Distance}m)</PvPMessage>
<PvEMessage>{Victim} {Reason}.</PvEMessage>
<SendToChat>true</SendToChat>
```

## Build
Target: .NET Standard 2.1. Put the Unturned / RocketMod DLLs into a `lib` folder next to the project, or:
```
dotnet build -c Release -p:UnturnedLib="D:\path\to\dlls"
```
Game DLLs are not included in this repository.

---
Author: TheMorgxx — Discord `TheMorgxx`. Custom Unturned / Rust plugins on request.
