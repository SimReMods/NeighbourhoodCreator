# Lot ground swatches

The ground swatches the Paint tool offers, as defined in `GroundSwatches` (src/NeighbourhoodCreator.Core/Model/GroundSwatch.cs). Each swatch has a grass end and a bare end; per tile the game picks a row between them from the tile's grass amount. A lot shows the one swatch painted most on its editable area. The id is the lot's global 52 value; 0 keeps the game's choice by house number.

Light = sunlit end, dark = full-shade end of the game's colour table. "Flat" = what flat, sunlit ground shows by day (shade 13, 5-6-5), as the editor draws it. Swatches 7 and up are not in the unmodified game.

| Global 52 | Name | Grass light | Grass dark | Bare light | Bare dark | Flat grass | Flat bare | Blade dots | Game |
|---:|---|---|---|---|---|---|---|---|---|
| 1 | Dirt | `#50743B` | `#0E3508` | `#9D7541` | `#513C12` | `#487038` | `#987038` |  | original |
| 2 | Sand | `#50743B` | `#0E3508` | `#DCD2AA` | `#BDB38B` | `#487038` | `#D8D0A8` |  | original |
| 3 | Snow | `#E6F0FF` | `#A1B4D2` | `#9D7541` | `#513C12` | `#E0ECFF` | `#987038` | yes | original |
| 4 | Leaves | `#907A38` | `#683C20` | `#754B28` | `#3A260E` | `#887430` | `#704820` |  | original |
| 5 | Soil | `#505C48` | `#0E180A` | `#5A482B` | `#47460F` | `#485840` | `#584428` |  | original |
| 6 | Clouds | `#E6F0FF` | `#A1B4D2` | `#14148C` | `#14148C` | `#E0ECFF` | `#101488` | yes | original |
| 7 | Savanna | `#9A9446` | `#4A4A12` | `#B88A55` | `#6B4A22` | `#909040` | `#B08450` |  | modified game |
| 8 | Red earth | `#6E7A3A` | `#283010` | `#B25E3A` | `#62301A` | `#687438` | `#A85C38` |  | modified game |
| 9 | Forest floor | `#3E6A30` | `#0A2808` | `#4E3A26` | `#24180C` | `#386428` | `#483820` |  | modified game |
| 10 | Gravel | `#5E7A48` | `#1A3010` | `#9A968C` | `#5A5650` | `#587440` | `#909088` | yes | modified game |
| 11 | Tropical | `#3E8A3A` | `#0A3A10` | `#E8D9A8` | `#C8B888` | `#388438` | `#E0D4A0` |  | modified game |
| 12 | Volcanic | `#4F6A3A` | `#12280C` | `#4A4642` | `#26221E` | `#486438` | `#484440` | yes | modified game |
| 13 | Frost | `#A8B8A0` | `#6A7A6A` | `#8E8070` | `#4E4438` | `#A0B498` | `#887C68` | yes | modified game |
| 14 | Marsh | `#56683A` | `#1A2410` | `#5C4A30` | `#2E2416` | `#506438` | `#584828` |  | modified game |
| 15 | Pavers | `#6E7A40` | `#283510` | `#D6B06E` | `#9A7F4F` | `#687438` | `#D0AC68` |  | modified game |
