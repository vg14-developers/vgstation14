# IV Drip machine locale strings

## Attachment / detachment

# Shown to the user who drags a patient onto the machine.
iv-drip-attached = {$patient} is now connected to the IV drip.

# Shown when a patient is detached via empty-hand click.
iv-drip-detached = {$patient} has been disconnected from the IV drip.

# Shown to the patient when they walk too far and yank the IV needle out.
iv-drip-yanked = The IV needle is yanked from your arm as you move too far away!

# Shown when the machine already has a patient attached.
iv-drip-already-attached = The IV drip already has a patient connected.

## Container insertion / ejection

# Shown when a container is successfully inserted.
iv-drip-container-inserted = You insert the {$container} into the IV drip.

# Shown when the container is ejected back to the user.
iv-drip-container-ejected = You remove the {$container} from the IV drip.

# Shown when a second container is attempted while one is already in.
iv-drip-container-already-inserted = The IV drip already has a container. Remove it first.

# Shown when the container is full and draw mode can no longer fill it.
iv-drip-container-full = The container is full — stopping draw.

## Mode toggle

# vg13 wording — shown to the user via to_chat when toggling.
iv-drip-mode-switched-draw = The IV drip is now taking blood.
iv-drip-mode-switched-inject = The IV drip is now injecting.

# Verb label — single label to match vg13's "Toggle Mode" verb.
iv-drip-verb-toggle-mode = Toggle Mode

## Examine strings

# Mode line — vg13 examine wording.
iv-drip-examine-mode-inject = The IV drip is injecting.
iv-drip-examine-mode-draw = The IV drip is taking blood.

# Patient line — attached.
iv-drip-examine-patient = Currently attached to: [bold]{$patient}[/bold].

# Patient line — none.
iv-drip-examine-no-patient = No patient is currently connected.

# Patient blood level (percent of normal).
iv-drip-examine-patient-blood = Their blood level is at {$percent}% of normal.

# Container line — present.
iv-drip-examine-container = Inserted container: {$container} ({$volume}/{$maxVolume}u).

# Container line — none.
iv-drip-examine-no-container = No reagent container inserted.
