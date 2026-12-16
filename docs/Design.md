# BIG TANGLE

*Population 212. Home of the World's Largest Ball of Twine. Today you start pulling it apart.*

A first-person incremental game about unwinding a roadside attraction, one strand at a time, until you find out what it was wound around.
One player. About ninety minutes to the first ending. Web, Windows, Mac, Linux, Android, iOS.

## 1. The idea

In 1911 a seamstress named **Orla Loomis** started winding a ball of twine in a field outside a desert town, and she never said why. Everybody in town added to it. It is eighteen metres across now: twine on the outside, then wool, Christmas lights, garden hose, cassette tape, steel cable, and under that something nobody alive has seen. A century of lost things is wound up inside.

Her granddaughter **Dot** owns it. The highway moved, the tourists stopped, and the bank wants the land. So Dot put a card in the diner window: *HELP WANTED. MUST BE ABLE TO PULL.*

The ball hums. It has always hummed. The more you pull, the tighter it gets.

**What is in the middle.** Not a ball of twine at all: a cocoon. Orla found a silk moth the size of a kitten in the winter of 1911, frozen half to death, and started wrapping it to keep it warm. It made silk. She kept wrapping. Its name is **Pearl**. Every postcard in the game mentions Pearl, and everybody who reads them assumes Pearl was a woman.

**Two endings.** *Sold:* hand Pearl to Mr. Worsted of Worsted & Sons Textile Mills. The town gets rich, the humming stops. *Let Go:* carry her up the water tower under the stars and open your hands.

## 2. Tone and look

Deadpan Americana, warm, a little eerie. Nobody in Big Tangle finds any of this strange. Jokes are short and dry, and never at the expense of the town.

Chunky toy-town low poly. Big soft bevels, slightly wonky angles, fat readable silhouettes, hand-painted signs, marquee bulbs, neon. Saturated desert palette: teal, tomato, mustard, cream, coral, plum on sand. No textures: vertex colour plus procedural shader detail (wood grain, knit stitches, rope strands). The day runs from pink morning through white noon and a long golden hour into a violet night full of neon, fireflies and glowing Christmas lights.

**The town gets cosier as you go.** Everything you sell goes into the knitting machine in the Yarn Barn, and the town wears the result. Cacti get sweaters, the water tower gets a tea cosy, telephone poles get leg warmers. It is the progress bar you walk around in.

Type: **Bungee** (signs, numbers, headings), **Overpass** (reading text, it is the highway sign typeface), **Pacifico** (neon and Hank's handwriting). All open licence.

## 3. The loop

| Step | What you do | What makes it feel good |
| --- | --- | --- |
| **Snip** | Hit the marked strap with the shears, left button. A few hits cut it. | One strap at a time wears a chalk line, and a ring counts the bites left. The blades close on the cut, strands snap and fray one by one, a plucked string note. Cut through, the halves drop and hang slack, and the line turns yellow |
| **Pull** | Right button on a slack strap. It comes off the ball along its whole length. | A glove grabs it, a rising *zzzzip*, dust line, the strap winds itself up into one big ball that bursts into little ones, and the basket catches them |
| **Run** | Pull again within three seconds and you have a *run*, like a run in a stocking. Every step is worth more, up to double. | Each pull plays the next note up a scale; the counter swings on a tag; at 10, 20, 30 a chord |
| **Rake** | Under the straps the ball is solid yarn. Dig into it with the rake, tunnel if you like. | Strands pop, tufts fly, the hole keeps the shape you gave it |
| **Gather** | Hold the basket button and loose yarn leaps into the basket. | Magnetic arcs, *plink plink plink* rising in pitch until *full* |
| **Sell** | Tip the basket into the hopper at the Yarn Barn. | Balls pour in one by one, the knitting needles clatter faster, the money counts up |
| **Spend** | Hank's Tailgate sells tools. Haggle for 20% off. | New toy in your hand, immediately and obviously better |

Around it: **chores** from Dot (one at a time, each opens something), **lost things** to dig up and carry to the Curio Counter, **tension** to manage, **cats** and **armadillos** that work for you, **breakfast** every morning (choose one of three permanent perks).

### What we fix from games like this
No tool durability. No one-material-per-bucket rule: the basket takes anything and shows it as coloured layers. No blackouts where you cannot see. No crawling in tunnels: you get Velcro Boots and walk on the ball, upside down if you like. The disaster is also an opportunity. Objectives always have a marker.

## 4. The ball

Radius 9 m, centre 8.4 m up, sitting in a concrete dish. From the outside in:

| Material | Where | Tool |
| --- | --- | --- |
| **Twine** straps | skin, 8.55 to 9.0 m from the centre | Shears, then pull |
| **Wool**, striped in fat bands of colour | 7.0 to 8.55 | Hand Rake |
| **Christmas lights**, still lit | pockets in the wool, upper half | Hand Rake |
| **Garden hose** | 5.5 to 7.0 | Bow Rake |
| **Gold braid** | rare veins in hose and cable | Bow Rake |
| **Cassette tape** | pockets in hose and cable | The Thresher |
| **Steel cable** | 4.0 to 5.5 | Angle Grinder |
| **The Old Knot**, tarred black | 3.0 to 4.0 | The Reverend (firework) |
| **Silk** | 1.6 to 3.0 | bare hands |
| the hollow | inside 1.6 | Pearl |

Every price, pay and strength is in one file: [Content.cs](../game/Assets/Scripts/Core/Content.cs).

**Button pockets**: round tins buried in the hose. Break one and it erupts in buttons, worth more than anything else that small.
**Lost things**: twenty-four curios, from a bowling ball to a canoe. Carry one to the Curio Counter; the first of each goes on the museum shelf.

### Tension
0 to 100%. Every snip, pull, rake and bang tightens the ball; it loosens slowly by itself. Working the same spot over and over strains it and counts double. The hum rises in pitch with it, the strands start to quiver.
At 100%: **SNAPBACK**. Twelve seconds. A huge *twang*; loose yarn flies up and whirls around the ball; holes that are not pinned wind themselves partly shut and straps grow back; you get spat out. It also flings buttons everywhere, so a brave player can farm it.
Calm it at the **Slack Shack** (crank mini game: stop the needle in the green, three times), with mothballs of patience, or by petting a cat. **Safety pins**, giant ones, hold a tunnel open for good.

### Velcro Boots
Mid-game. Press the boots button near the ball and *down* becomes *towards the ball*. Walk up the side, stand on top, hang underneath, stroll down your own tunnel. Gravity gets weaker towards the middle, so you can always jump out. Press again to drop off.

## 5. A day

7 AM to 9 PM in eight real minutes. Breakfast at the diner (pick one of three). Work. From 6:30 PM the moths come for loose yarn. At nine Dot rings the bell, you get your pay slip, you sleep at the motel.

**Events**, one every few minutes from day two: the **tour bus** (a minute of tourist prices, everything +50%), a **dust devil** that sweeps loose yarn into a heap by the barn, a **golden tumbleweed** to catch, **moth night**, the **county inspector** (keep tension under 50% for a minute, get $$).

## 6. Places

Ball in the middle at (0, 0). Unity coordinates, +Z is north, buildings face the ball. The highway runs east to west along the south.

| Place | Model | Position (x, z) | Opens |
| --- | --- | --- | --- |
| Entrance arch, the player starts here | `entrance_arch` | 0, -38 | always |
| Dot's ticket booth | `ticket_booth` | -13, -27 | always |
| **Yarn Barn**, sells yarn | `yarn_barn` | 27, 2 | chore 1 |
| **Hank's Tailgate**, the shop | `hank_truck` | 20, -20 | chore 2 |
| **Slack Shack**, lowers tension | `slack_shack` | 21, 21 | first time tension passes 55% |
| **Gift Shop** with the Curio Counter and museum shelves | `gift_shop` | -28, -4 | chore 4 |
| **Cherry Picker**, lifts you up the ball | `cherry_picker` | 0, 15 (drives round the ball) | chore 5 |
| **Cattery** | `cattery` | -22, 18 | chore 7 |
| **Armadillo Ranch** | `ranch` | -6, 31 | later |
| **Diner** | `diner` | -30, -32 | always (mornings) |
| **Starlite Motel** with the lounge and the arcade cabinet | `motel` | 30, -38 | always |
| **Water tower** | `water_tower` | 12, 44 | finale |
| High striker | `high_striker` | 10, -30 | chore 12 |

## 7. People and animals

**Dot Loomis**, 65, owner. Folding chair, megaphone, sun visor. Talks to you over the yard speakers.
**Hank**, sells out of a pickup. *Hank* is also a length of yarn; he has heard the joke.
**Mr. Worsted**, Worsted & Sons Textile Mills. Grey suit, grey car, very polite.
**The cats**: Bobbin, Purl, Tuft, Selvedge, Moxie and Gus. They unravel things for a living.
**The armadillos**: Roly, Dozer, Pill and Margaret. They curl up and roll through loose yarn until it sticks, then roll to the barn.
**Moths**: as big as dinner plates, soft, hungry, not evil. They are trying to get somebody out.
**Pearl.**
