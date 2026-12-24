# The Boudhanath Stupa

The stupa stands in the game at its real size, one game metre to a real one. This page has the references it was read from, the structure and proportions taken off them, how it is built, how to look at it, and what was simplified. Asked for in [#700](https://github.com/albalaeff/Everest-Game/issues/700).

It is a place of worship. The eyes, the numeral between them and the mantra are copied from the real ones, never restyled; nothing is sold, fought over or staged on it; the way round it is clockwise, with the stupa on the walker's right.

## References

Looked at, never copied: no photo pixel is in the game. All the pictures are on Wikimedia Commons under the file name given.

| # | Picture | Author, licence | What it shows |
|---|---|---|---|
| 1 | Boudhanath Stupa-IMG 7048 | Bijay Chaurasia, CC BY-SA 4.0 | The whole monument from a roof, front on: the proportions above the dome were measured here |
| 2 | Boudha Stupa IMG 7804 2018 36 | Harry Paudyal, CC BY-SA 4.0 | The eyes head on: their outline was measured here |
| 3 | Bodnath renove | Jacquesderosier, CC BY-SA 4.0 | The harmika without its cloth: the mark between the brows, the gilt sheets |
| 4 | The intricate walls around Boudhanath (17807854686) | Jorge Láscar, CC BY 2.0 | The wall, its coping and small finials, bells |
| 5 | Katmandú, panorámicas (1999) 07 | LBM1948, CC BY-SA 4.0 | The ring of niches round the dome's foot, lime runs |
| 6 | Boudha Stupa 4 | Rajeshdulal, CC BY-SA 4.0 | East side, the small stupas in the court, the wall |
| 7 | Prayer wheels Boudnath, 1974 | John Hill, CC BY-SA 3.0 | Five wheels in a niche |
| 8 | Bodnath-Stupa-08-2007-gje | Gerd Eichmann, CC BY-SA 4.0 | The parasol close up |
| 9 | འཁོར་@बौद्धनाथ | Jean-Marie Hullot, CC BY 3.0 | A niche with its curtain, the wheels' relief |
| 10 | Bouddhanath, 2009 | Etter Studio, CC BY 2.0 | From the air |
| 11 | BoudhanathStupa | Indiver Badal, public domain | The dome and the flags from below |
| 12 | Bauddhanaath0569 | Sundar1, CC BY-SA 3.0 | The spire from a corner, the cloth round the harmika |
| 13 | Boudhanath Stupa with prayer wheels in foreground | Trieyes, CC BY-SA 4.0 | Evening: the wall's niches lit |
| 14 | Prayer Wheels in Monastery - Boudhanath (13967729045) | Adam Jones, CC BY-SA 2.0 | The mantra in Ranjana letters, in relief |
| 15 | Bodhaunath Stupa 100 | Shahriar Amin Fahim247, CC BY-SA 4.0 | West side with the wall |
| 16 | Bodhaunath Stupa 101 | Shahriar Amin Fahim247, CC BY-SA 4.0 | The wall's niches in a row |
| 17 | Bodhaunath Stupa 102 | Shahriar Amin Fahim247, CC BY-SA 4.0 | The stupa at the end of a lane |
| 18 | Bodhaunath Stupa 104 | Shahriar Amin Fahim247, CC BY-SA 4.0 | Drone view: the plinths' exact plan |
| 19 | Boudhanath Stupa view from Kapan Height-IMG 9815 | Bijay Chaurasia, CC BY-SA 4.0 | From far away: the outline against the city |
| 20 | Buddha Stupa - Nepal 2013 01 | Thomas Fuhrmann, CC BY-SA 4.0 | From a corner above: the terraces and stairs |
| 21 | Boudha 2018-03-06 aa | Christopher J. Fynn, CC BY-SA 4.0 | Level view in low sun |
| 22 | Categories "Boudhanath by night", "Butter lamps in Nepal", "Sunsets in Kathmandu" | several, CC BY and CC BY-SA | Evening light, lamps |

Plans and texts:

- [© OpenStreetMap contributors, ODbL](https://www.openstreetmap.org/copyright): the ways [56688295](https://www.openstreetmap.org/way/56688295), 235084185 and 421288398 (the three plinths), 421288394 and 421288397 (drum and dome), 421288399 and 244677433 (harmika and spire), [56688296](https://www.openstreetmap.org/way/56688296) (the wall). Every size in plan comes from these.
- Google Maps' satellite view, looked at only, for the paving and the ring of houses.
- [Studio Matrx, Boudhanath Stupa architecture](https://www.studiomatrx.org/guides/boudhanath-stupa-architecture): the parts in order and what they stand for.
- Tom Young, [Boudhanath Stupa: Reflections on Living Architecture](https://www.academia.edu/8543144): plinths of 7, 6 and 6 feet, a drum of 4 feet with 108 niches above it, a dome 120 feet across, thirteen steps in gilt copper, saffron water thrown in arcs.
- [Wikipedia, Boudha Stupa](https://en.wikipedia.org/wiki/Boudha_Stupa): 36 m high; rebuilt above the dome after the 2015 earthquake and reopened on 22 November 2016.
- The sources already in [kathmandu-sacred.md](kathmandu-sacred.md).

## Structure and proportions

From the ground up, in metres. The numbers are in `Core/Kathmandu/BoudhaPlan.cs`, which everything near the stupa reads.

| Part | Real | In the game |
|---|---|---|
| Wall round the precinct | An uneven polygon of about 16 sides, 103 × 99, 2 high, prayer wheels in niches: 147 niches of 4 or 5 | A regular 16-sided one, 95 across, 2.15 high, 140 niches, 630 wheels |
| Three plinths | Each a square cross with two steps in every corner (twenty corners): 80.6, 62.2 and 49.2 across; 2.1, 1.8 and 1.8 high | The same |
| Drum | Round, stepped, 38 across, 1.2 high; on it a ring of 108 niches, each with a small stone figure | The same, with a plain seated figure in each niche |
| Dome | About 34 across and 10.6 high: flatter than a half ball, lime over brick, bumpy, with long runs, saffron arcs making the petals of a lotus | The same |
| Harmika | A gilt square of 8 m; the eyes on all four sides; a cornice, and a cloth with bands of yellow, blue, green and red | The same |
| Spire | Thirteen square gilt steps, 7.8 wide at the foot and 3.0 at the top, 7.6 high | The same |
| Crown | A small square pavilion with lotus beads, the parasol (4.8 across, with a deep fringe), four struts, a lotus bud and the finial | The same |
| Height | 36 (Wikipedia); 38 to 43 measured off the photos | 37.4 |

The plan is a mandala: the plinths are the earth, the dome water, the spire fire, the parasol air and the finial space; the thirteen steps are the stages to awakening. The eyes look to the four quarters from under heavy lids. Between the brows is the urna, the mark of wisdom, and where a nose would be the Nepali numeral one (१), for the unity of all things.
