# QR Code Generator: testing record

Only results that were actually observed are recorded here.

## Environment
| | |
|---|---|
| OS | Windows 11 Home 26H2 (build 26300) |
| Date | 2026-12-21 |

## Automated tests
`cd tests; dotnet run -c Release`: 29 passed, 0 failed.
- **Published vectors:** Reed-Solomon generator polynomials of degree 7, 10, 13 and 17; format-information bit strings for L, M, Q and H with mask 0; version-information strings for versions 7, 8 and 40; alignment-pattern positions for versions 1, 2, 7, 14, 21, 32 and 40; total codewords per version; data codewords per version and level for 15 versions; capacity limits at version 40 (7089 digits, 4296 capitals, 2953 bytes at L; 3057, 1852, 1273 at H); the codewords of "HELLO WORLD" at 1-M (data and error correction); the numeric example 01234567.
- **Internal consistency:** all 32 format codes differ by at least 7 bits; block layout for all 160 version/level pairs; data capacity grows with version (this caught a typo in the first draft of the block table).
- **Penalty rules:** hand-made blank and checkerboard grids with exact scores; the 1011101 finder-like pattern counted in rows and columns, at the edge, and not when broken; the automatically chosen mask has the lowest of the 8 scores.
- **Round trip with an independent decoder** (in the tests; it reads the finished matrix, rebuilds the function-pattern map itself, reads both format-information copies and the version information, unmasks, de-interleaves, checks that every Reed-Solomon syndrome is zero, parses the bit stream and checks the padding): every version 1 to 40 at every level filled to capacity (160 codes); numeric and alphanumeric texts of 0 to 120 characters plus 500, 2000, 4296 and 7089 characters; URLs, Wi-Fi, vCard and Unicode text (accents, euro sign, Chinese, an emoji) at every level; all 8 masks at all 4 levels. A flipped module is detected.
- **Content:** Wi-Fi escaping of `\ ; , : "`, open networks, hidden flag, missing name or password; MECARD and vCard escaping and exact output; email addresses (valid and invalid), subject and message percent-encoding; phone number clean-up and rejection.
- **Output:** PNG pixel-by-pixel check at 1, 3 and 10 pixels per module (only black and white, 4-module quiet zone, exact size); SVG parsed as XML and rebuilt into the same module grid.

## Real app (2026-12-21, release exe)
- [x] Opens with an empty form (no sample), and with the two sample modes. Light and dark screenshots of the web-address and Wi-Fi views viewed: no clipped text.
- [x] The preview shows the code and the details line (version, modules, mask).

## Not tested
- [ ] **Scanning with a real phone camera or scanner app.** No scanner was available, so no claim is made that a phone reads these codes. The independent decoder in the tests proves the codes follow the structure and error-correction rules, but it was written by the same author as the encoder, from the same understanding of the standard.
- [ ] Save PNG / Save SVG through the file dialog, Copy image and pasting it into another program, by hand.
- [ ] Moving the size slider, switching every content type and security type, and typing in every field, by hand in the window.
- [ ] The Contact and Email layouts on screen (window height on a small display).
- [ ] The very large codes (version 40) in the preview and at 64 pixels per module.
- [ ] Windows 10. High DPI (150 % and above). Screen readers and keyboard-only use.
- [ ] Wi-Fi codes against a real phone joining a real network (including networks whose name or password is only hexadecimal digits).
