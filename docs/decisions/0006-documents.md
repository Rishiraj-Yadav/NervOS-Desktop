# 0006 | Document processing and export

M4 extends [0003](0003-data.md) and supersedes no previous decision. Verify T12–T15 with synthetic fixtures and fake providers.

## Context and choice

The three built-ins and opted-in profiles need editable text from one local file. A remote parser would disclose a document before approval. OCR and additional processes fall outside scope. Infrastructure uses strict UTF-8 for TXT and [PdfPig 0.1.16](https://www.nuget.org/packages/PdfPig/0.1.16) for PDF. The stable package includes .NET 9 assets compatible with this .NET 10 build. The [maintained project](https://github.com/UglyToad/PdfPig/releases) declares Apache-2.0 in the package manifest. Retain the license and applicable attribution notices in distributions. Review parser updates and rerun boundary tests before changing the pinned version.

## Extraction

Read one selected fixed-drive file once on a background thread. Reject UNC paths, alternate streams, redirected components, offline files and mismatched formats. Never follow embedded actions, fetch URLs, scan sibling files or render images. The WPF drop and keyboard picker use the same adapter. The test profile confines file operations to its own temporary folder.

Limit the input to 10,000,000 bytes, 50 pages and 20,000 UTF-16 code units. Reject blank, malformed, protected and image-only input. Use strict parsing, nesting depth 64, content-order text and line breaks between pages. Limit decoded filter output to 32 MiB per document. Preflight Flate expansion in blocks and allow ASCII85 and ASCIIHex decoding. Unsupported filters can prevent extraction. These are admission limits. In-process parsing has no hard CPU or heap isolation. Complex layouts can yield unexpected reading order, so users review and edit the extracted text.

The review captures the exact instructions, text, destination and optional basename. Adapters send instructions and text only. The existing local model check reserves space for the prompt, template and output before chat. The cloud catalog keeps the 20,000-character input ceiling plus at most 4,000 instruction characters and a 4,096-token output budget. No input splitting, silent truncation or retries.

## Export and retention

Store the optional basename with the saved result. Keep file identities and case-normalized path fingerprints in memory for the session. Reject source matches, multiple hard links, redirects and alternate streams. Require a new destination for a document result reopened after restart. The user must confirm replacement of an existing eligible target. Stage UTF-8 output in the destination directory before moving it into place. Never open the exported content automatically. Markdown can contain links or markup that other viewers interpret.
