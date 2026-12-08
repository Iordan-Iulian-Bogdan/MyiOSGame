# RICOSEU — Design decisions

Decisions that refine or change `Document_Design_Joc_AR_Ricoseu.pdf` (v1.0).
Newest first. When this file and the PDF disagree, this file wins.

## 2026-12-08

### Technology
- **Engine stack:** Unity 6.6 + AR Foundation (ARKit underneath). RealityKit is not used.
- **No LiDAR (iPhone Air):** cover comes from detected planes. Detected horizontal
  surfaces above the floor (tables, sofa seats) are extruded down to the floor as solid
  boxes, so they block direct shots, occlude drones and remain bounce surfaces.
- **Aiming:** touch first. Finger aiming via Vision (native iOS plugin) comes later and
  can only be built and tested on a Mac.
- **Ricochet:** raycast-based reflection, not rigidbody bullets, so the predicted path
  matches the real shot exactly.

### Damage rule (anti-cheese)
- A shot damages a drone only if it bounced at least once **and** the drone was hidden
  (no direct line of sight to the player) when the shot was fired.
- Direct hits do zero damage but must give clear "deflected" feedback (sparks, ping,
  shield shimmer) so they don't read as a bug.
- **Exposed drones are immune.** While a drone is out of cover (peeking, telegraphing,
  firing) nothing damages it, bounced shots included. Exposure is purely a threat to
  dodge; the player's window to deal damage is while the drone is hidden. Hits on an
  exposed drone get the same "deflected" feedback as direct hits.

### Shield drone
- Projects a shield onto one detected plane. Bounces off a shielded plane do not count
  toward damage (the bullet still reflects, but the bounce is void).

### Scoring
- The ricochet bonus rewards **more** bounces: +50 per extra ricochet (as in the PDF).

### Walls behind hiding drones (deflector panels)
- A drone hidden low behind cover can only be hit by a shot banked off something behind or
  above it (a floor bounce that clears the cover passes over the drone). Real rooms always
  have walls, so walls are the intended backstop.
- If no wall was detected behind a hiding drone (within 2.5 m), the game places a
  **deflector panel** there: a free-standing metal plate (1.4 x 1.8 m) with thin cyan edges
  that bullets bank off like a wall. It is not cover; drones never hide behind it.
- Panels are placed 0.55 m behind the drone's hiding spot and follow it if the player walks
  around. Verified in simulation: every hidden drone in waves 1-3 was reachable.

### Cover in every room
- The game **always** adds artificial structures (crates, barriers, pillars in the
  military-industrial style) on the detected floor, in addition to any real furniture,
  so drones always have somewhere to hide, even in a bare room.
- Artificial cover behaves like real cover: blocks direct shots, occludes drones, is a
  valid bounce surface.
