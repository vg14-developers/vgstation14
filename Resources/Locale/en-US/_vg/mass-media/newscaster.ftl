## Newscaster entities — vg parity with vg13 newscaster.dm

# Newscaster (wall machine)
ent-Newscaster = newscaster
    .desc = A wall-mounted news terminal. Tune in to the station feed, post stories, and get alerts.

# NewscasterFrame (construction frame)
ent-NewscasterFrame = newscaster frame
    .desc = A construction frame for a newscaster.

# NewscasterSecurity (security variant)
ent-NewscasterSecurity = security newscaster
    .desc = A wall-mounted security terminal. Can broadcast wanted alerts across the station feed network.

# ComputerFeedNetwork (editorial console)
ent-ComputerFeedNetwork = feed network console
    .desc = An editorial console connected to the station feed network. Manage channels, post stories, and issue wanted bulletins.

# NewscasterElectronics (board)
ent-NewscasterElectronics = newscaster electronics
    .desc = An electronics board for newscaster circuitry. Can be swapped with a screwdriver.

# ComputerFeedNetworkCircuitboard (computer board)
ent-ComputerFeedNetworkCircuitboard = feed network console board
    .desc = A computer printed circuit board for a feed network console.

## Construction graph step names

construction-graph-tag-newscaster-electronics = Newscaster Electronics

## Feed-reader PDA cartridge

feed-reader-cartridge-notification-header = Station Feed
