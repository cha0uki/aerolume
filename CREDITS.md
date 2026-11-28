# Credits

## 737 cockpit displays
The Boeing 737 PFD, engine display (EICAS) and standby instrument (ISFD) are ported to C# from **xpopengc**. xpopengc is part of [xpcockpit](https://github.com/retostockli/xpcockpit) by Reto Stockli and contributors, and is based on the OpenGC project by Damion Shelton (GPL). The ported files keep their original copyright headers. `tools/ogc2cs.py` regenerates the port from the upstream sources.

The xpopengc "Cockpit*" fonts are **not** used, because their licence forbids redistribution. Aerolume draws text with its own stroke font.

## Aircraft
The 737-800, 787-8 and AL-220 exterior models and liveries are procedural and original to Aerolume.

## User-imported content
Models imported in the app (for example a cockpit `.glb`) stay on the user's device. They are never part of this repository or the app bundle.
