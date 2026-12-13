# Phase 8 image evaluation

The evaluation used 12 distinct CC-licensed Commons JPEGs: five healthy/ordinary plants, four tomato leaves with visible symptoms, two non-plant controls and one blurry foliage image. One symptom image was scanned again after a prompt revision. Provenance, licenses and SHA-256 hashes are listed in `docs/qa/evidence/phase8-real-image-20261212/manifest.json`; original images are not redistributed by this repository.

Observed outputs included recognition of visible spots and rejection of the dog/mountain controls, but also unsupported outdoor-scene and disease wording. Results were marked uncertain; this small convenience set does not establish agricultural diagnosis accuracy. Poor-image rejection was observed in limited cases only.

**Verdict:** real-image semantic grounding **FAIL / NO-GO**. Keep the feature advisory and experimental. Do not describe confidence as calibrated probability or promote recommendations as confirmed disease labels.
