# Native Armory data

Functions reads the existing character schemas and the operator-provided 3.3.5a DBC directory. No client data is distributed in Git or Docker images. The Web receives only public character projections: no account, gold, bank, inventory or credentials.

Talent.dbc/TalentTab.dbc and the canonical English Spell.dbc provide full class-tree coordinates, rank spells, prerequisites and names. character_talent.specMask and characters.activeTalentGroup/talentGroupsCount select the saved builds. Highest known rank counts once, shared masks apply to both builds, and glyphs come from character_glyphs plus GlyphProperties.dbc. The tree is read-only. Specialization labels reflect the tree with the most spent points, including a tie; role-specific FastForward profiles remain separate.

character_stats supplies Resources, Attributes, Defense, Melee, Ranged, Spell and Resistance values. The UI shows saved values, not a live recalculation of buffs. Rage/Runic Power storage units are normalized. Missing rows remain unavailable, never zero-filled. On the existing server enable PlayerSave.Stats.MinLevel=1 and PlayerSave.Stats.SaveOnlyOnLogout=0; both options are reloadable in the supplied custom core. Reload config and normal player saves populate the table without a world restart. An offline character without a saved row needs its next actual in-game save.

Professions use character_skills.value and its actual max. Known crafting/enchanting recipes intersect character_spell with SkillLineAbility.dbc and recipe spell effects. Profession IDs and recipe names stay canonical English. Achievements combine character_achievement dates with Achievement.dbc and Achievement_Category.dbc, excluding statistic counters and hidden unearned records; faction restrictions are respected. Completed and missing records can be searched and paged in the character view.

The native read/registration SQL identity additionally needs SELECT on character_talent, character_spell and character_glyphs for each configured character schema. No game UPDATE/DELETE permission is needed by the portal. The operator applied exactly these nine SELECT grants across the existing three schemas; no schema or native container was replaced.

The public list keeps a persistent datagrid header through loading/error/empty states. Search, Realm/Class/Faction/Level/online filters and sortable headings live there. Page size and paging remain below the grid; there is no separate advanced filter panel.

Talent inspection uses a reserved, sticky readout before the trees. Selecting a first/deep node keeps focus on that node and exposes the full name/rank/prerequisite readout in the same viewport. Changing build or narrow-screen tree clears obsolete details. The tree is still read-only and uses the existing theme tokens.
