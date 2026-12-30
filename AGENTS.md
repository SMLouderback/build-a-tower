# Build-A-Tower

This is the 2.5D tower game. Cursor and Antigravity share these rules.

## Follow

- Workspace: `../AGENTS.md`
- Unity runtime: `.cursor/rules/unity-dev.mdc` and `../.cursor/rules/unity-dev.mdc`
- Economy: `.cursor/rules/economy-systems.mdc`
- Art: `../.cursor/rules/build-a-tower-art-vision.mdc`
- Build menu: `../.cursor/rules/build-a-tower-art-vision.mdc` plus the workspace user rules for square menu icons and the 2-column strip

## Runtime

- Pool people, room instances, UI cells, floating text, and short-lived effects.
- Rent, maintenance, demand, and tier values stay in `EconomicBalancingManager` / `MacroEconomicController`.
- Gameplay and presentation pass metrics in. They do not write tenant state or rents.
- No magic numbers for rents, upkeep, or unit size in behaviour scripts.

## Look

- Orthographic 2.5D dollhouse cutaway. Muted wood, concrete, office, and hotel materials.
- `#FF00FF` is the chroma key plate only.
- Room faces live under `Art/Dollhouse/`. Grid cells are 128 px at 128 pixels-per-unit.
- Do not restore `Art/Offices/` or `Art/Hotels/` panorama cutaways.

## Editor

- Unity MCP for this project is the Unity CLI bridge: `unity mcp --project-path` this folder.
- Leave Unity External Script Editor pointed at Cursor.
- Verify a change once and keep the evidence.
