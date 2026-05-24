[h1]Gene Ledger[/h1]

Gene Ledger is a technical utility for RimWorld (Biotech DLC) that provides a centralized database for tracking and locating genetic material currently present on the map. It aggregates data from living pawns and corpses to provide a searchable, real-time overview of your colony's genetic pool.

[h2]Technical Overview[/h2]

[h3]Data Collection & Scope[/h3]
The mod scans all spawned actors on the current map to index genetic data:
[list]
[*] [b]Living Carriers:[/b] Indexes genes from all player-controlled colonists, prisoners, and slaves.
[*] [b]Corpses:[/b] Scans all corpses on the map to identify genes held within biological remains.
[*] [b]Genepacks:[/b] Scans all genepacks on the map floor and inside connected gene banks.
[*] [b]Enemy Pawns:[/b] Optionally indexes genes from hostile humanlike pawns (disabled by default via Legend toggle).
[*] [b]State Detection:[/b] Automatically identifies the environmental state of genetic material, specifically marking carriers that are [b]Frozen[/b] or [b]Rotting[/b].
[/list]
[h3]Advanced Search Syntax[/h3]
The ledger features a custom recursive-descent parser for complex gene filtering. Supported search parameters include:
[list]
[*] [b]Plain Text:[/b] Matches against gene labels or category names.
[*] [i]category:[name][/i] - Filters by specific gene category.
[*] [i]mod:[name][/i] - Filters by the source mod providing the gene.
[*] [i]xeno:[name][/i] - Filters for genes that are members of a specific XenotypeDef.
[/list]
[b]Quantitative Biostat Metrics:[/b]
[list]
[*] [i]c:[op][value][/i] - Complexity (e.g., c:<=3).
[*] [i]m:[op][value][/i] - Metabolism (e.g., m:>2).
[*] [i]a:[value][/i] - Archite cost (e.g., a:1).
[/list]
[b]Logical Operators:[/b] Supports boolean logic using & (AND), | (OR), ! (NOT), and parentheses () for nested queries.

[hr][/hr]

[h3]Interface & Interaction[/h3]
[list]
[*] [b]Dynamic Grouping:[/b] Toggle between grouping genes by functional category or by the origin of their carriers (Colonists, Slaves, Prisoners, Corpses, Genepacks, and Enemies).
[*] [b]Sorting Modes:[/b] Sort entries alphabetically, by Complexity (High), Metabolism (High/Low), or Archite Cost.
[/list]
[b]Navigation:[/b]
[list]
[*] [b]Left-click:[/b] Opens the standard gene information card.
[*] [b]Right-click Gene:[/b] Opens a context menu to [b]Apply Ability[/b] (cast available abilities from your pawns) or [b]Go To[/b] (jump to carrier).
[*] [b]Right-click Search:[/b] Instantly clears all active search text.
[*] [b]Click Legend:[/b] Toggles the visibility of specific gene sources (Colonists, Slaves, Prisoners, Corpses, Genepacks, or Enemies).
[/list]
[b]Visual Indicators:[/b] UI uses color-coded borders to identify carrier types — Cyan (Colonists), Amber (Prisoners/Slaves), Gray (Corpses), Purple (Genepacks), Red (Enemies). Status badges (❄/~) indicate frozen or rotting tissue.

[h3]Implementation & Performance[/h3]
[list]
[*] [b]Zero Passive Impact:[/b] The mod does not utilize a background tick system; as long as the Gene Ledger menu is closed, the mod has zero performance impact on the game.
[*] [b]Efficient UI:[/b] While the menu is open, the data is cached and only refreshes every 900 ticks (15 seconds at normal speed) to ensure smooth performance even with large numbers of carriers.
[*] [b]Clean Integration:[/b] Injected via MainButtonDef XML; the mod requires no Harmony patches and maintains high compatibility with other mods.
[/list]

[h2]Change Log[/h2]
[h3]2026-03-01[/h3]
[list]
[*] [b]Added:[/b] Genepack indexing — genes inside genepacks on the map floor and stored in gene banks now appear in the ledger with a [b]purple[/b] border. Toggle via the [b]Genepack[/b] legend chip.
[*] [b]Added:[/b] Enemy pawn indexing — genes of hostile humanlike pawns are now tracked with a [b]red[/b] border. Disabled by default to prevent clutter; enable via the [b]Enemy[/b] legend chip.
[*] [b]Improved:[/b] "Group: Origin" mode now shows separate sections for Colonists, Slaves, Prisoners, Corpses, Genepacks, and Enemies.
[/list]
[h3]2026-02-26[/h3]
[list]
[*] [b]Refactored Context Menu:[/b] Unified the gene carrier menu to include an [b]"Apply Ability..."[/b] sub-menu. You can now cast relevant abilities directly from the ledger. For example, you can use "Incorporate" ability from the [url=https://steamcommunity.com/sharedfiles/filedetails/?id=2920751126]Big and Small - Genes & More[/url] mod directly on a corpse with a gene you want to incorporate, and a pawn to incorporate with.

Video example:
[img]https://files.catbox.moe/masof1.gif[/img]
[*] [b]Smart Ability Targeting:[/b] The menu filters targets based on ability requirements (e.g., resurrection abilities only list corpses, while social abilities only list living pawns).
[*] [b]Granular Source Toggles:[/b] The Legend is now interactive. Click [b]Colonist, Slave, Prisoner, or Corpse[/b] to toggle their visibility in the grid.
[*] [b]UI Polish:[/b] Added a detailed tooltip for the [b]Refresh[/b] button, a persistent right-click hint on gene cards.
[/list]

[h2]Compatibility[/h2]
[list]
[*] No known incompatibilities found.
[/list]

[h2]Credits[/h2]
[list]
[*] [b]Author:[/b] [url=https://steamcommunity.com/profiles/76561198358321286/]Waggish Pluto[/url]
[/list]