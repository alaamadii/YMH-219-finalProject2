# Onboarding package format v2

Schema v2 is a supported legacy import format. It retains every v1 top-level field and adds the required `KnowledgeTags` array. Strict JSON rules still reject unknown properties, comments, trailing commas, excessive nesting, empty files, reparse-point inputs, and files over 5 MiB.

Each knowledge-tag record contains:

| Field | Meaning |
| --- | --- |
| `KnowledgeId` | ID of a knowledge record included in the same package |
| `Name` | Normalized lowercase tag using letters, numbers, hyphens, underscores, or periods; maximum 40 characters |

The section is limited to 5,000 records. Every tag must reference packaged knowledge, and duplicate `(KnowledgeId, Name)` pairs are rejected. An empty array is valid and is always emitted when an export has no tags; a missing array is invalid for schema v2.

Import validates the full graph before opening the write transaction. It assigns new project and child IDs, remaps each tag to the new knowledge ID, and inserts the project, content, relationships, tags, and one import event atomically. A validation or database failure leaves no partial imported project.

Schema v1 remains accepted only as a compatibility import with no `KnowledgeTags` field. New writes use [schema v3](format-v3.md), preventing accidental downgrade or schema ambiguity. Neither legacy version includes credentials, settings, activity history, database metadata, unrelated projects, machine paths, or archived child records selected outside the active export inputs.
