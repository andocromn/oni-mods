# Changelog: Flexible Water Cooler

Each version's entry is what goes in the Steam Workshop change notes when it's uploaded.

## 1.0.0 (unreleased)

First release.

- Adds a liquid input to the Water Cooler's bottom-left corner.
- With a pipe connected, the cooler takes any liquid and serves whichever liquid it holds the most of, and the beverage picker is hidden. Without one, duplicants deliver the chosen beverage by hand as usual.
- Drinks have consequences:
  - Water, milk and ink: unchanged.
  - Polluted water: vomiting and food poisoning.
  - Salt water and brine: Thirsty.
  - Murky brine: vomiting, food poisoning and Thirsty.
  - Ethanol: Tipsy (+2 morale, -3 athletics for half a cycle).
  - Nectar: Sugar Rush (+2 athletics for half a cycle).
  - Sap: Sugar Rush and Sticky Mouth (-2 morale for half a cycle).
  - Resin: Sticky Mouth.
  - Phyto oil: vomiting, slimelung and Diarrhea (bladder fills much faster, slower toilet use and Flatulence, for half a cycle).
  - Crude oil and petroleum: vomiting, Diarrhea and Drank Something Awful.
  - Fish milk: the milk effect.
  - Liquid nuclear waste and liquid uranium: 350 rads, enough for major radiation sickness and its vomiting, plus Drank Something Awful so they don't come back for more. For a cycle the drinker also glows like a Glow Stick duplicant: light, a radiation aura and the trait's radiation resistance. Without radiation in the game, it counts as "anything else".
  - Anything else: vomiting and Drank Something Awful.
- Vomit is the usual polluted water plus the drink itself, both full of food poisoning germs (slimelung germs for phyto oil).
- Drank Something Awful lasts 3 cycles: about 20% extra stress in total and -3 athletics. Until it wears off, the duplicant won't use any Water Cooler, either to drink or to cool down.
- Drinks above 60 °C scald and drinks below -10 °C cause brain freeze, with 1 HP of damage per 10 °C beyond the limit, up to 50 HP.
- Germs in the liquid still infect duplicants as in vanilla.
- Bionic duplicants are unaffected by drink effects.
- Requires game build 766087 or later.
