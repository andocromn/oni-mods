# Changelog: Geyser Calculation

Each version's entry is what goes in the Steam Workshop change notes when it's uploaded.

## 1.0.0 (unreleased)

First release. Replaces Automatic Geyser Calculation, which stopped working with the late-2026 Quality of Life update. This is new code, not the original mod updated.

- Adds a Flow Information section to the geyser information panel: average flow while active, buffer for the gaps between eruptions, total average flow, and buffer for dormancy.
- Adds heat output above 95 °C for hot geysers, or cooling output up to 20 °C for cold ones: while erupting, on average while active, in total, and per eruption, with how many steam turbines that heat could run.
- For steam geysers and vents, shows how many steam turbines the steam can feed directly, with a warning when it's too cold for a turbine or hotter than it can use.
- Includes geotuner boosts in every figure.
- Figures that depend on dormancy show "(Requires Analysis)" until the geyser is analyzed.
- Requires game build 766087 or later.
