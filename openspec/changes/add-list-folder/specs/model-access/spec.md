## ADDED Requirements

### Requirement: List a folder
The read tool `list_folder` SHALL return the names of the files and folders directly in one folder of the reviewed commit, one per line, folders
first with a trailing `/`. It SHALL list at most 200 entries and say how many are not shown. It SHALL read only inside the repository and SHALL
need neither a working copy nor a fetch.

#### Scenario: Folder with documents
- **WHEN** the model asks `list_folder` for `src/Orders/docs` with the files `design-Orders.md` and `api-orders.md` and the folder `images`
- **THEN** it gets the lines `images/`, `api-orders.md` and `design-Orders.md`

#### Scenario: Large folder
- **WHEN** a folder has 237 entries
- **THEN** the answer has 200 names and the line `… 37 more, not shown`

#### Scenario: No such folder
- **WHEN** the model asks for a folder the commit does not have, or for the path of a file
- **THEN** it gets `error: folder not found: <path>` and the call goes on

#### Scenario: Path outside the repository
- **WHEN** the model asks for `../other` or `a/../../other`
- **THEN** the listing is refused
