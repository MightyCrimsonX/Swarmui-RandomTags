# Swarmui-RandomTags

A SwarmUI extension for generating randomized Danbooru prompt tags from curated CSV datasets (`attire.csv`, `action.csv`, `expression.csv`) with automatic tag co-occurrence resolution via `requiring.txt`.

## Features

- Adds a toggleable **Random Tags** parameter group to the left generation sidebar.
- Three independent category sliders (range `0` to `20`) with per-category safety filtering:
  - **[RT] Attire Tags** (default: `6`), **[RT] Attire Safety** (`All`, `Safe`, `Sensitive`, `NSFW`, `Explicit`), and **[RT] Allow Cosplay** (default: `false`, omits tags containing `cosplay` when disabled).
  - **[RT] Action Tags** (default: `1`) and **[RT] Action Safety**.
  - **[RT] Expression Tags** (default: `1`) and **[RT] Expression Safety**.
- Outputs tags with spaces instead of underscores (e.g., `long sleeves`, `open mouth`) while preserving symbol-only emoticons.
- Reproducible tag sampling tied to SwarmUI's Wildcard Seed / generation seed.
- Automatic dependency resolution using `Data/requiring.txt` so selected action or feature tags automatically include any missing required attire tags without duplicating already-selected tags.
- Works across all SwarmUI backends and models without modifying core files. Disabling the **Random Tags** group leaves ordinary generations unaffected.

## Installation

1. Place this folder at `SwarmUI/src/Extensions/Swarmui-RandomTags/`.
2. Ensure `Data/attire.csv`, `Data/action.csv`, `Data/expression.csv`, `Data/requiring.txt`, and `Data/nsfw_list.txt` are present inside the extension's `Data/` directory.
3. Restart SwarmUI so the extension is compiled and loaded on startup.

## Usage

1. In the left generation parameter sidebar, locate the **Random Tags** group and enable its toggle.
2. Adjust the sliders, safety filters, and **[RT] Allow Cosplay** toggle as needed.
3. Insert one or more prompt tags into your prompt:
   - `<random_clothes>`: Inserts random attire tags using the **[RT] Attire Tags** slider count.
   - `<random_action>`: Inserts random action tags using the **[RT] Action Tags** slider count, plus any missing required attire tags from `requiring.txt`.
   - `<random_expression>`: Inserts random expression tags using the **[RT] Expression Tags** slider count.
   - `<random_tags>`: Inserts attire, action, and expression tags together in one tag, with `requiring.txt` dependencies resolved.
4. You can also override a slider count inline for a single tag, e.g. `<random_clothes:4>`.

### Example Prompt

```text
1girl, solo, <random_clothes>, <random_action>, <random_expression>
```

Or using the combined tag:

```text
1girl, solo, <random_tags>
```

## Updating and Uninstalling

- **Update**: Pull the latest changes in `SwarmUI/src/Extensions/Swarmui-RandomTags/` (or update via `Server` -> `Extensions`) and restart SwarmUI.
- **Disable / Uninstall**: Disable or remove the extension from `Server` -> `Extensions` (or delete the `SwarmUI/src/Extensions/Swarmui-RandomTags/` folder) and restart SwarmUI. Server extension management actions require a restart to take effect.

## Notes

- CSV datasets use a two-column `tag,count` format.
- `requiring.txt` uses newline-delimited JSON objects with `tag`, `category`, and `required_attires` fields.
