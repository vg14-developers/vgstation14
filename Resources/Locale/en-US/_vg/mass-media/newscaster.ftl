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

## Newspaper

newscaster-ui-print-newspaper = Print Newspaper
newspaper-window-title = The Griffon
newspaper-window-empty = No news to print.
newspaper-window-wanted = WANTED

ent-Newspaper = newspaper
    .desc = An issue of The Griffon, the station newspaper.

## Feed-reader PDA cartridge

feed-reader-cartridge-notification-header = Station Feed
feed-reader-ui-off-station = Not connected to a station feed network.
feed-reader-ui-notification-on = Notifications: On
feed-reader-ui-notification-off = Notifications: Off
feed-reader-ui-notification-tooltip = Toggle new-story PDA alerts for this cartridge.
feed-reader-program-name = Feed Reader
ent-FeedReaderCartridge = feed reader cartridge
    .desc = A program for reading the station feed network. Read-only; pings on new stories.
