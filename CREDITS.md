# Credits

Contents, unless otherwise specified, AGPLv3: [LICENSE](LICENSE).
VRChat/Unity linking exception: [LICENSE_ADDENDUM](LICENSE_ADDENDUM).

| Asset | Source | Author | License |
| --- | --- | --- | --- | --- |
| `Packages/com.vrchat.core.bootstrap/` | VRChat's package bootstrapper, vendored unmodified from <https://github.com/vrchat-community/template-package> | VRChat | [VRCHAT DISTRO LICENSE FILE](Packages/com.vrchat.core.bootstrap/License.md) |
| `Assets/Mochie/` | Mochie's Unity Shaders v1.76 (free package), subset: Standard shaders, shared includes, editor UI, lookup textures. Modified for the apartment's night mode: `Standard Shader/StandardDefines.cginc` includes the Light Volumes 3.0 package's `LightVolumes.cginc` instead of the bundled copy, `StandardLighting.cginc` dims baked light and reflections at night, and `Common/ApartmentNight.cginc` is new. On Quest and phones LTCGI is left out. Left out: water/glass/rain textures, the GIF tool and `csc.rsp`, a proprietary header font (Century Gothic), and a Patreon logo; the editor falls back without them. <https://github.com/MochiesCode/Mochies-Unity-Shaders> | MochiesCode | MIT ([Assets/Mochie/LICENSE.txt](Assets/Mochie/LICENSE.txt)); bundles VRC Light Volumes' `LightVolumes.cginc` (MIT, REDSIM) |
| `Assets/USharpVideo/` | USharpVideo v1.0.1 (UdonSharp video player), subset: player, UI, shaders, styles, icons (Feather, MIT); files unmodified. Left out: the Examples folder (demo scene, lightmaps, sample buttons). <https://github.com/MerlinVR/USharpVideo> | Merlin | MIT ([Assets/USharpVideo/LICENSE.txt](Assets/USharpVideo/LICENSE.txt)) |
| `Packages/red.sim.lightvolumes/` (VPM dependency, not in git) | VRC Light Volumes 3.0: the baked volumes that light avatars and moving parts, the switchable lamps, night mode. <https://github.com/REDSIM/VRCLightVolumes> | REDSIM | MIT |
| `Packages/at.pimaker.ltcgi/` (VPM dependency, not in git), `Assets/_pi_/`, `Assets/Gizmos/LTCGI_Screen_Gizmo.png`, `Assets/LTCGI-Generated/` | LTCGI 1.7.3: the TV's realtime area light. `Assets/_pi_/` holds the files LTCGI copies out of its package (its USharpVideo adapter and include shim), unmodified; `Assets/LTCGI-Generated/` is its generated data. Credited in-world on the utilities card. <https://github.com/PiMaker/ltcgi> | _pi_ (PiMaker) | MIT |
| `Assets/Apartment/Audio/Doors/` | Door sounds `doorOpen_1/2.ogg`, `doorClose_1-4.ogg` from Kenney's RPG Audio pack, unmodified. <https://kenney.nl/assets/rpg-audio> | Kenney (kenney.nl) | CC0 1.0 |
| `shell_wall`, `shell_vinyl`, `shell_carpet` normal and mask textures | Bumps, shine and shading estimated by Comfy Tatami (a machine-learning material estimator) from the apartment's own scan photos, then cleaned up by script. <https://comfy.org/comfy-tatami/> | This project | Same as this repository |

## Parody Brand Ledger

Every real brand in the apartment is replaced in-world by a parody. Reuse these
names before inventing new ones. Real brands are never recorded here.

| Parody | Appears on | Description |
| --- | --- | --- |
| All board games and book spines | `hutch_items`, `games_hutch` | Own covers, one design each: Mage Night-Light, WHIZ-ISH, Avaloaf, One Desk Dungeon, Mascarpone, Maiden's Quiche, Dunno Now, Tragedy Hula-Hooper, Sushi No-Party, Tragic Maze, EXIT-ish: The Professor's Lost Keys, COSMOSS, Deceptiscone, Sidereal Confusion, Dixit Didn't, Raptoast, Valiant Snores, The Mild Unknown Tarot, Quinoa, Mellow & Yawnzee, Tigers & Euphemisms, Tiny Frowns, EGG, Spirit Eyeland / Greater Than Gnomes, Battletuck / CATNAP, Decent: Journeys in the Mildly Dim, Blood Bowl of Soup, Iconoclutter |
| Breathe-ish, swampbasics (vitamaybe, Ahem DM), Sneezeless, Croak Relief, Owtinol, Boo-Boo Tape, croakseptic | `linen_first_aid`, `linen_shelf_4` | Medicine boxes |
| Cat Astrology, Knots for naps | `cable_box` | Books by the plant |
| chillvana | `portable_ac` | Air conditioner and its spec sheet |
| Chipsy, chippy, softish, fluffballs, Dermalade, Silkish | `linen_shelf_2`, `linen_shelf_3` | Cotton, tissues and lotions |
| Clean Fears | `counter_coffee` | Yellow spray bottle |
| Coldsnap, Wrinklope, Unstinkable, zit happens, beigeful, Loo Lagoon | `bath_counter_items`, `toilet_top`, `bath_floor_items` | Bathroom bottles and tubes |
| Dr. Squawk, Nutty Petal, Mocha & Bee | `dresser`, `dresser_plush` | Tins and boxes among the plushies |
| Dribble Ultra | `counter_corner` | Dish soap |
| fizzle, Oat Puffs, fresh brite, Quillhaven | `tv_wall`, `room_bits` | Boxes, papers and a book by the TV |
| Germinator | `bath_counter_items` | White oval with a green germ wearing sunglasses; blue script wordmark. |
| Glacier Burp | `dining_clutter` | A lopsided white ice-cube outline with rising bubbles; tall white condensed wordmark on red. |
| gnatnap, Picnic Panic, HAUL, glowmo, Coilworks, hunch test | `linen_shelf_1`, `linen_shelf_2` | Boxes in the linen cupboard |
| Grumble Grounds | `counter_coffee` | Coffee bag |
| grumbleworks | `range`, `dishwasher` | Appliance badge |
| kettlish | `counter_corner` | Kettle |
| Lathertron | `shower_caddy` | Gold droplet with bubbles; brown serif lowercase wordmark. |
| Limeyish | `dining_clutter` | A half lime slice beside a white lowercase wordmark on a green panel, over speckled white. |
| loafington, Beans? probably, veg probably | `counter_corner`, `kitchen_clutter` | Bread and food labels |
| (no parody: the real prints, posters, keychains, canvas, city map, mix tape label and vase and bowl prints, `bedroom_art`, `hall_canvas`, `pictures`, `mouse_pad` and `keepsakes` albedo textures, are photo-derived and stay out of git) | `bedroom_wall_art`, `entry_art`, `room_bits`, `desk`, `tv_wall`, `hutch_items` | Blank on a fresh clone |
| Mister Sippy, Brewed Filters, Hot-ish | `kitchen_clutter`, `counter_coffee` | Coffee maker and coffee things |
| Noodle Goblin, Crunchums, tidypod, Hoopla, moo | `bedroom_corner` | Boxes on the bedroom floor |
| Paperling | `tv_wall` | Printer paper box |
| Pinchy | `dining_clutter` | Blue rounded badge with a white wordmark and a little crab claw, red italic "sprinkle!", yellow label. |
| Plumbubble | `shower_caddy` | Three violet bubbles; white rounded lowercase. |
| Rice Capade, Slice of Life | `kitchen_clutter`, `counter_corner` | Rice sack and bread bag |
| Rolly Polly, Towelings | `linen_floor`, `linen_pile` | Paper rolls |
| Sardeen Machine | `dining_clutter` | A white fish with a red eye and a red rounded wordmark on a yellow band. |
| Slatherby | `bath_counter_items` | Navy oval, white droplet, italic serif wordmark. |
| Oweezap, Clicksy | `couch_items` | Pain gel box and a TV remote |
| comfi | `sneakers`, `bedroom_shoes` | Shoe labels, with a double chevron as the side mark |
| Smudgebuster, Scrubtastic, Mist Opportunity, Gunk-B-Gone | `bath_counter_items`, `linen_shelf_1` | Wipes and sprays |
| Snowstopper | `shower_caddy` | A worried white snowflake over a teal band; navy wordmark. |
| Soakington, Napsody, Zippo-Loppo | `kitchen_clutter` | Paper towels, napkins and bags on the fridge |
| Sprig & Twig | `shower_caddy` | Line-drawn five-leaf sprig; italic serif. |
| Sunny | `tv_wall` | Cardboard game box |
| Swishco | `bath_counter_items` | Teal wave under a rounded lowercase wordmark. |
| tumblewump | `washer_dryer` | Control strip wordmark |
| Vaguely State University | `entry_art` | The framed diploma, with nobody's name on it |
| Snack Patrol, Nap Hotline, SnoozeWorks | `fridge`, `kitchen_clutter` | Fridge magnets and a joke sticker |
| Drip Skirts, Caffeine Filters Basket Cases, Cling & Sulk | `kitchen_clutter`, `counter_coffee` | Coffee filters and plastic wrap |
| Red-ish Pepper, Napcore i0, How to Fold a Fitted Sheet (Volume Nine) | `dining_clutter` | Spice jar, a computer sticker and a book |
| Weekly Nap Comics | `tv_wall` | Comic by the TV |
| Sleepy Ocean, Sea of Snacks, Naperica | `dresser` | Names on the globe |
| napforce | `desk` | Graphics card in the computer |
| verve, Dangly | `room_bits`, `cable_box` | Small tags and labels |
| Wallaboo | `bath_counter_items` | Cream circle, purple swoosh, serif wordmark. |
