# Vertical Hideout – Ultrawide Support

An add-on for [**Vertical Hideout**](https://forge.sp-tarkov.com/mod/2530/vertical-hideout) by *tarkin*
that makes its hideout layout behave correctly on displays wider than 16:9.

It does **not** replace, modify or redistribute any part of Vertical Hideout. It installs alongside it
as a separate BepInEx plugin and adjusts the layout at runtime.

At 16:9 (and anything narrower) this add-on does nothing at all — Vertical Hideout behaves exactly as
its author wrote it.

---

## What it does

Vertical Hideout anchors its module list, overlay buttons and lighting picker to the **left edge of
the UI canvas**. On a wider-than-16:9 display that canvas grows horizontally, so those elements stay
welded to the physical screen edge while the rest of the hideout stays centred — drifting 330 units
away on 21:9, and 960 on 32:9.

This add-on pulls them back toward a centred 16:9 safe area, by an amount derived from your actual
aspect ratio.

## Installation

1. Install [Vertical Hideout](https://forge.sp-tarkov.com/mod/2530/vertical-hideout) 1.1.0 or newer first.
2. Extract the release archive into your SPT install root.
3. Launch. The config file is generated on first run.

```
<SPT install>/
└── BepInEx/
    ├── config/
    │   └── com.verticalhideout.ultrawide.cfg               (generated on first run)
    └── plugins/
        ├── tarkin.hideoutuirevamp.dll                      (Vertical Hideout — untouched)
        └── MyButtHasARash.VerticalHideout.Ultrawide.dll    (this add-on)
```

It must be `BepInEx/plugins` — `BepInEx/patchers` is for Cecil preloader patchers and is never scanned
by the chainloader, so a plugin placed there would silently never load.

To uninstall, delete `MyButtHasARash.VerticalHideout.Ultrawide.dll`. Vertical Hideout is unaffected.

## Configuration

`BepInEx/config/com.verticalhideout.ultrawide.cfg`, editable live with ConfigurationManager (F12) —
changes apply immediately, no restart.

| Setting | Default | Purpose |
|---|---|---|
| **Enable ultrawide support** | `true` | Master switch. Off = untouched Vertical Hideout. |
| **Resolution override** | `Auto` | `Auto` measures the live canvas. Set e.g. `3440x1440` only if detection is wrong for your setup (borderless windowed, DSR/DLDSR, monitor spanning). Unreadable values fall back to `Auto`. |
| **Safe area bias** | `0.5` | How far the UI is pulled in from the screen edge. `0.0` = against the edge (stock Vertical Hideout), `1.0` = edge of a centred 16:9 safe area, `0.5` = halfway. |
| **Reference aspect ratio** | `1.7778` | The aspect the layout was authored for. Anything wider counts as extra space. |
| **Additional horizontal offset** | `0` | Manual nudge in canvas units (1 unit = 1px at 1920×1080). |
| **Debug logging** | `false` | Logs resolution, aspect, canvas metrics and every `RectTransform` touched. |
| **Dump UI hierarchy** | `false` | Dumps the canvas, its `CanvasScaler` and the `RectTransform` chain around each patched element, once per hideout open. |

`Safe area bias` is the one to reach for if the UI sits closer to — or further from — the screen edge
than you like. At 3440×1440 it moves the module list between x=10 (`0.0`) and x=340 (`1.0`); the
default lands it at x=175.

Nothing is written to the log during normal play beyond a single startup line.

## Licence

MIT — see [LICENSE](LICENSE). Vertical Hideout is a separate MIT-licensed project by *tarkin*
([source](https://github.com/bmpq/spt-hideoutuirevamp)); none of its code is included or redistributed here.
