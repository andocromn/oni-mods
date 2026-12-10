# Changelog: Flexible Water Cooler

Each version's entry is what goes in the Steam Workshop change notes when it's uploaded.

## 1.0.0 beta (unreleased)

First release, as a beta. Effects may change depending on feedback; comments and suggestions are welcome.

- Adds a liquid input to the Water Cooler's bottom-left corner.
- With a pipe connected, the cooler takes any liquid and serves whichever liquid it holds the most of, and the beverage picker is hidden. Without one, duplicants deliver the chosen beverage by hand as usual.
- Drinks have consequences:
  - Water, milk and ink: unchanged.
  - Polluted water: vomiting and food poisoning.
  - Salt water and brine: Thirsty.
  - Molten salt: Thirsty. At 801 °C or more it also scalds for the full 50 HP.
  - Murky brine: vomiting, food poisoning and Thirsty.
  - Ethanol: Tipsy (+2 morale, -3 athletics for half a cycle).
  - Nectar: Sugar Rush (+2 athletics for half a cycle).
  - Liquid sucrose: Sugar Rush. It melts at 186 °C, so it scalds too.
  - Sap: Sugar Rush and Sticky Mouth (-2 morale for half a cycle).
  - Resin: Sticky Mouth.
  - Phyto oil: vomiting, slimelung and Diarrhea (bladder fills much faster, slower toilet use and Flatulence, for half a cycle).
  - Crude oil and petroleum: vomiting, Diarrhea and Drank Something Awful.
  - Fish milk: the milk effect.
  - Naphtha: vomiting, Diarrhea and Drank Something Awful, like petroleum.
  - Mucus: vomiting and slimelung, with slimelung germs in the vomit.
  - Latex: Sticky Mouth.
  - Liquid nuclear waste and liquid uranium: 350 rads, enough for major radiation sickness and its vomiting, plus Drank Something Awful so they don't come back for more. For a cycle the drinker also glows like a Glow Stick duplicant: light, a radiation aura and the trait's radiation resistance. Without radiation in the game, it counts as "anything else".
  - Anything else: vomiting and Drank Something Awful.
- Some exotic liquids give buffs, often with a price. They still scald or freeze, but don't cause vomiting:
  - Liquid oxygen: Deep Diver's Lungs, half the oxygen use for 1 cycle.
  - Liquid hydrogen: Lighter Than Air, flight as if in a Jet Suit (no fuel, no visible jets) for 1.5 cycles. The cold from drinking it (50 HP of brain freeze) only lands when it wears off. If it ends mid-air, they drop.
  - Liquid chlorine: Chlorinated for 3 cycles. Toilets, accidents and vomit carry no food poisoning germs from them.
  - Molten steel: Dupe of Steel, immune to heat damage for 1.5 cycles, including the steel's own burn, and they don't get Toasty Surroundings. When it ends they take 90 damage.
  - Magma: Magma Skin for 1.5 cycles. Standing in magma doesn't scald them, make them Toasty or Sopping Wet, or make them hold their breath; other hot liquids and gases still burn. The magma's own burn (50 HP) only lands when Magma Skin wears off.
  - Molten iron: Iron Dupe, heat doesn't hurt them up to 1000 °C for 1.5 cycles, and they don't get Toasty Surroundings. The iron's own burn (50 HP) only lands when Iron Dupe wears off.
  - Super coolant: Chilled to the Core for 10 seconds, then Super-Frostproof, immune to cold damage and Chilly Surroundings for 1 cycle.
  - Molten lead: Lead Poisoning (-10 science for 10 cycles) and Lead-Lined (full radiation resistance for 1 cycle). Scalded Mouth, but no HP lost to the heat.
  - Molten gold: Gilded, +50 decor for 1 cycle. Scalded Mouth, but no HP lost to the heat.
  - Mercury: Mad Hatter for 3 cycles: -5 science, random 5% stress spikes, and errands picked at random instead of by priority (needs and emergencies still come first).
  - Liquid carbon dioxide: Fizzy, +1 morale for half a cycle.
  - Liquid sulfur: Rotten Breath, -25 decor for 1 cycle.
  - Liquid phosphorus: Phosphorescent, a soft light for 1 cycle.
  - Visco-gel: Plugged Up, no bladder need for 1 cycle, then Diarrhea when it wears off.
  - Biodiesel: Greased Lightning, +3 athletics for half a cycle, then Diarrhea when it wears off.
  - While a buff lasts (Lead-Lined, for lead), the duplicant won't use a Water Cooler. Steel, magma, iron and hydrogen are the exception: drinking again restarts the buff, so a duplicant who keeps drinking it every cycle never takes the held-back hit.
- Vomit is the usual polluted water plus the drink itself, both full of food poisoning germs (slimelung germs for phyto oil).
- Drank Something Awful lasts 3 cycles: about 20% extra stress in total and -3 athletics. Until it wears off, the duplicant won't use any Water Cooler, either to drink or to cool down.
- Drinks above 60 °C scald and drinks below -10 °C cause brain freeze, with 1 HP of damage per 10 °C beyond the limit, up to 50 HP.
- The cooler's Refreshing Touch (heat resistance) only comes from a drink under 35 °C that doesn't cause vomiting or Drank Something Awful. Overheated duplicants won't use a cooler as a cooling station while it holds anything else.
- Germs in the liquid still infect duplicants as in vanilla. Only food poisoning spreads by drinking; slimelung and zombie spores in a drink do nothing.
- Bionic duplicants are unaffected by drink effects.
- With Flexible Soda Fountain installed, sodas made from other liquids carry the same effects as those liquids from the cooler, and sodas made with hydrogen, oxygen, polluted oxygen, natural gas, chlorine or sour gas give their own effects (see that mod's page).
- Requires game build 766087 or later.
