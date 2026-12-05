# Accessibility and keyboard-navigation requirements

**Status:** UI requirements only; not verified because the DevExpress application is not implemented.

The desktop shell must support logical tab order, visible focus, keyboard activation, project switching, list/grid navigation, Escape cancellation where safe, and standard copy shortcuts. Buttons and fields require meaningful accessible names. Status must never rely on color alone; Planned, In Progress, Blocked, Completed, and Verified require text labels and distinguishable icons.

Validation and network/database errors must move focus to a useful recovery action and remain readable without transient toast timing. Progress, timeline, evidence trust, AI disclosure, and incomplete bounded dashboard states require textual explanations. Long operations must expose a cancellable busy state without freezing the UI.

Manual verification must cover keyboard-only completion of F01–F11, Windows scaling at 100/150/200%, high-contrast mode, screen-reader names for core controls, and focus restoration after dialogs. Record actual results only after the UI exists.
