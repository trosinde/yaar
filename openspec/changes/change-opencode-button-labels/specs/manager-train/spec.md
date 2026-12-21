## MODIFIED Requirements

### Requirement: Improve and add cases in OpenCode
Every button that hands work to OpenCode SHALL say so in its name: "Improve in OpenCode", "Add cases in OpenCode" and
"Find candidates in OpenCode", also as the next step in the rules table and on To do. They SHALL open OpenCode in the
project's rule folder (OpenCode Desktop by its project link, else `opencode <folder>` in a console) and copy the prompt
for the skill to the clipboard, and say both. Without OpenCode they SHALL show the download hint of "Settings › Assistant".

#### Scenario: Improve with OpenCode Desktop
- **WHEN** OpenCode Desktop is installed and the user clicks "Improve in OpenCode" for DEMO-005
- **THEN** OpenCode opens the rule folder and the clipboard holds "Use the skill yaar-gym-improve for rule DEMO-005 in
  project demo."

#### Scenario: Next step names OpenCode
- **WHEN** DEMO-002 lacks a good case
- **THEN** its next step in the rules table says "Add cases in OpenCode"
