# Trees in Everest

The Kathmandu map compresses the valley. Its height and slope masks guide planting. The exact trees, sizes, mix, pruning and thresholds are art choices. No vegetation is added to the Icefall or summit route.

## Field references

| Setting | Model choices | Evidence |
| --- | --- | --- |
| Stream banks and lower woods | Utis (*Alnus nepalensis*) has an upright crown with rounded, toothed leaves. Chilaune (*Schima wallichii*) has narrower blades on ascending shoots. | [Kathmandu Valley forest assessment, §2](https://kuklpid.org.np/Content/Upload/document/safeguard/B64809C0-4FE4-43A8-8D3D-BAF701B2A5B4.pdf#page=22) and [Shivapuri field study](https://pmc.ncbi.nlm.nih.gov/articles/PMC8580687/) |
| Sunny lower slopes | Chir pine (*Pinus roxburghii*) carries whorls high on a straight, russet bole. Long needles hang from tufted tips in bundles of three. | [Shivapuri forests](https://link.springer.com/article/10.1007/s44274-025-00205-x) and [Virginia Tech dendrology](https://dendro.cnre.vt.edu/dendrology/carddetail.cfm?ID=780) |
| Upper forest | Himalayan brown oak (*Quercus semecarpifolia*) spreads over lower tree rhododendrons (*Rhododendron arboreum*) with terminal clusters of long evergreen leaves and red flowers. The bloom is a spring detail, without a full phenology simulation. | [Nepal Department of National Parks and Wildlife Conservation](https://dnpwc.gov.np/media/files/Special_Bulletin_2072.pdf#page=110) and [forest composition study](https://link.springer.com/article/10.1007/s44274-025-00205-x) |
| Street, park and temple | Pipal (*Ficus religiosa*) has broad, irregular forks and heart-shaped leaves with long drip tips. Swayambhu also has chir, chilaune and katus (*Castanopsis indica*). | [Swayambhu religious forest](https://swoyambhu.org/religious-forest.html), [Nepal Tourism Board](https://trade.ntb.gov.np/wp-content/uploads/2023/04/natural-treasures-of-nepal-insides.pdf#page=71) and [pipal description](https://www.cmch-vellore.edu/wp-content/uploads/sites/14/2023/11/Pipal-Tree.pdf) |
| Airport approaches | Camphor (*Cinnamomum camphora*), jacaranda (*Jacaranda mimosifolia*) and silky oak (*Grevillea robusta*) have contrasting glossy blades, paired leaflets and deeply divided silvery foliage. | [Tribhuvan University roadside survey, table 1](https://elibrary.tucl.edu.np/JQ99OgQIizUxyjI9nB0on9OyLkqsGIf4/api/core/bitstreams/19b01154-fe20-444a-9014-3476849f80bd/content#page=61) |
| Private gardens | Guava (*Psidium guajava*) branches low and carries opposite leaf pairs. False ashoka (*Monoon longifolium*, listed as *Polyalthia longifolia*) has a narrow curtain of hanging leaves. These are cultivated trees in Nepal. | [Singha Durbar inventory, entries 179 and 185](https://giwmscdnone.gov.np/media/pdf_upload/1.-Journal-of-Plant-Resources_2019-Full_ncv1xjz.pdf#page=84) |

## Runtime and review

The models and procedural leaf textures are original. They reuse Everest’s own Swayambhu bark and leaf art. External references supplied botanical information only.

* ValleyFlora grows two seeded skeletons per species and projects two views of each onto a shared atlas. Distant stands use crossed profiles in a single batch. The nearest nine stands use tapered branch meshes with folded sprays. Between 22 and 16 m, shoots change individually to lateral twigs with separate broadleaf blades or tufts of needles. The close mesh loads at 24 m and stays until 29 m, so the batch change happens outside the visible transition. All three views use the same roots, placement and branch skeleton.
* TreeHabitat uses the bank mask and the height difference from north to south. The artist thresholds use compressed world units. StreetMesh retains the permanent street trunk contacts. ValleyFlora owns the streamed woodland trunks. Swayambhu's monkey routes use the original primary boughs.
* Compare the two airport verges at X 600–644, Z 130 and 170, the park at (−372, −2), the river banks and the northern ridge. Inspect sheltered garden crowns, low forks, and the change from near wood to distant profiles. Compare adjacent frames in wind, checking for a planted base, continuous joints and delayed leaf movement. Check the climbable trees from the temple stair as well.
