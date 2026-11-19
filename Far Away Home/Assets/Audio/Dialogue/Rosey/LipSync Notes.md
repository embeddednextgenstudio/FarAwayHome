Rosey lip-sync repair

The existing speech source now binds the lowerJaw bone actually weighted to Rosey's face. The lower teeth are children of this jaw. Lower-lip, upper-lip and mouth-corner bones receive small additive offsets driven by the speech envelope. Additive transforms are removed before reapplication and restored on disable. Speech takes priority over gum chewing.

Both Rosey prefabs are configured with an 8-degree jaw cap and 5.5 audio sensitivity. The shared dialogue source notifies this component for imported and generated lines. New dialogue audio uses the same path automatically.

This is audio-driven mouth animation, not authored phoneme-by-phoneme facial capture.
