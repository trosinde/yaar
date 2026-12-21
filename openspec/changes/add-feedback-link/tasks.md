# Tasks: add-feedback-link

**Planned, not to be built yet** – start only when the owner says so.

## 1. Check first
- [ ] 1.1 Go through every log write of manager, command line and YAAR Web and list what it carries; fix anything that holds code, finding text, comments or secrets. Verify: the list in `docs/architecture.md`, a test that logs of a demo run contain none of the demo secrets, URLs or comment texts.

## 2. Build
- [ ] 2.1 Redaction service in `Yaar.Application` with the rules of the design. Verify: unit tests with synthetic URLs, paths, names, keys and git messages.
- [ ] 2.2 "Feedback" in the manager shell and the tray menu. Verify: ViewModel test for the issue address and body; `DesignGuidelineTests`.
- [ ] 2.3 "Feedback" in the YAAR Web shell. Verify: `WebDesignTests`, end-to-end test reads the link.
- [ ] 2.4 Manual chapter "Feedback" with the note "public on GitHub"; README line. Verify: `build/check-docs.py`.
