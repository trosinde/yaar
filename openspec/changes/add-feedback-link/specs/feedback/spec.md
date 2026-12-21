## ADDED Requirements

### Requirement: Feedback opens a prefilled issue
The YAAR Manager, its tray menu and YAAR Web SHALL offer "Feedback", which opens the browser on a new issue of the YAAR
repository with title and body filled in. YAAR SHALL NOT hold a token for this and SHALL NOT send anything itself.

#### Scenario: Feedback from the manager
- **WHEN** the person clicks "Feedback" on the page Train › Gym
- **THEN** the browser opens a new issue whose body names the YAAR version, the client, the operating system and the page, and nothing else

### Requirement: No project data in feedback
The prefilled text SHALL hold no project, repository, organisation, person or host name, no URL, file path, branch,
pull request or work item number and nothing that looks like a key. The page SHALL say above the text "Public on
GitHub – no project data".

#### Scenario: Redacted error report
- **WHEN** the person adds error details after a git error in a repository with a URL and a file path in its message
- **THEN** the report shows the kind of error and its exit code, YAAR's own stack frames and placeholders, but neither the URL nor the path nor the message text

### Requirement: Logs are never attached as they are
YAAR SHALL NOT attach or paste a log file into feedback.

#### Scenario: No log upload
- **WHEN** the person opens feedback
- **THEN** there is no way to attach a log file
