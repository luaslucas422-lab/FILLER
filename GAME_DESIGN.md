# FILLER - design decisions

Answers from the 20-question kickoff, 27 Nov 2026.

| # | Question | Answer |
|---|---|---|
| 1 | Inspiration | GILLA (the multiplayer ape VR horror game), with Gorilla Tag movement |
| 2 | Platform / engine | Unity, Meta Quest + PC VR |
| 3 / 7 | Players are | Lemurs |
| 4 | Gorilla Tag modes | Researched; tag-style modes replaced by horror modes once GILLA was confirmed |
| 5 | Paintbrawl / build mode | Neither for now |
| 6 | Multiplayer | Photon PUN 2 |
| 8 | Movement feel | Classic and floaty |
| 8 (map) | Main map | Abandoned theme park (Lemur Land) |
| 9 | Modes | Loot run, Play as the monster, Hazard crossing, Escape run |
| 10 | Monster senses | Hears voice chat, hears movement, sees your flashlight |
| 11 | Main monster | Broken mascot (Filler) |
| 12 | Lobby size | 10 players |
| 13 | Hazard crossing | Log flume (something lives in the water) |
| 14 | Economy | Tickets for cosmetics |
| 15 | Art style | Retro PS1 horror |
| 16 | UI | Wrist watch menu |
| 17 / 19 | Name | FILLER (also the mascot's name) |
| 18 | Extras | Private room codes, basic anti-cheat, report/mute, Lantern Night Light |
| 20 | First deliverable | Unity project + GitHub repo |

## Tuning numbers (first pass, change after playtests)

| Thing | Value |
|---|---|
| Player max jump speed | 6.5 m/s (Filler player x1.3) |
| Filler wander / investigate / chase | 2.2 / 3.6 / 5.6 m/s (x0.6 with room Night Light) |
| Voice hearing radius | 120 m per unit of mic level, max 32 m |
| Movement noise | quiet below 2.2 m/s hand speed, max 22 m |
| Flashlight seen from | 30 m |
| Close sight | 6 m, 120 degree cone |
| Fuse fix noise | 35 m |
| Round lengths | Loot Run 10:00, Be Filler 2:00, Log Flume 3:00, Escape Run 8:00 |
| Sonar ping | every 45 s |

## Ticket payouts

| Mode | Payout |
|---|---|
| Loot Run | Pot split per player: full share if you clocked out, half if caught, quarter if time ran out (min 5) |
| Be Filler | Survivor 40 / caught 10. Filler player: 80 if everyone was caught, otherwise 20 |
| Log Flume | First across 50, finished 20, otherwise 5 |
| Escape Run | Escaped 60, otherwise 10 |

Players start with 50 tickets. Shop prices run from 80 (Party Hat) to 750 (Ticket Crown).
