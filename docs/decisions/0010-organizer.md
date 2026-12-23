# 0010 | File Organizer

**Context.** Phase 14 authorizes a built-in File Organizer with mandatory Phase 13 review. The original document-to-model workflow still accepts one bounded document. Organizing is a separate, explicit local operation with no model.

**Decision.** Use the [Core extension policy](../../src/NervOS.Core/Agents/OrganizerPolicy.cs) for up to 25 selected files in one local folder. Offer one registered operation, files.organize, to the organizer identity alone. A regular profile or model cannot supply move instructions. Ask every time or block. Use the existing single pending approval and opaque ID. Only the [application manager](../../src/NervOS.Application/Engine/OrganizerManager.cs) holds the prepared operation. The view receives read-only display text and buttons to decide.

The [Windows adapter](../../src/NervOS.Infrastructure/Documents/FileOrganizer.cs) inspects file metadata and specific target names without reading contents or listing siblings. A preview shows the base folder, new category folders and each relative move. Claim the approval once under the engine gate. Perform file work outside that gate on the background thread used by the desktop for file operations. Reject concurrent tool requests. Recheck authority before creating each folder and before moving each file.

Pin ancestor directories, check the selected files and destination folders against their reviewed identities, and acquire all source handles before making changes. Compare size and last-write time as well as identity and creation time. Move by handle under the same parent with replacement disabled. The Windows [FILE_RENAME_INFO contract](https://learn.microsoft.com/en-us/windows/win32/api/winbase/ns-winbase-file_rename_info) defines the no-replacement flag. Report each outcome. Keep an in-memory reverse plan for the most recent batch that moved files. Undo requires its own approval and preflight.

**Alternatives.** Scanning a directory would include unselected names. Automatic conflict renaming would change approved destinations. Automatic rollback could overwrite work performed after a move. Durable undo would require a recovery protocol and storing paths.

**Consequences.** Moves are sequential and a batch is not atomic. Stop at the first failure. Empty category folders may remain. A process crash may leave a partial batch and cannot recover the undo plan. Suspend and shutdown invalidate remaining authority and clear undo. Metadata checks cannot detect all edits made while preserving metadata. The agent classifies by extension only. No database migration, provider, scheduled job, dependency or new process.

**Checks.** [Phase 14 checks](../testing.md#phase-14-organizer-checks). Extends 0009 for this operation only. The three previous tools remain read-only.
