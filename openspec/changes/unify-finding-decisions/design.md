# Design: unify-finding-decisions

- **D1 One class, a store behind it.** `FindingDecisions` holds the whole workflow and knows neither file nor database.
  `ITriageStore` has two methods, `Load` and `Record`; `Record` gets the decision that counted before, so a store with one row
  per finding can replace it. The store of the manager reads local and shared decisions together and writes the local file,
  which stays the outbox.
- **D2 Place, not number.** `TriageMatch.Assign` already matches by commit, rule, file and nearest line. Two findings of one rule
  at the same line could not be told apart (the second was never decided), so `TriageEntry.Occurrence` says which one it is; it
  is 0 for nearly all and missing in old files. `TriageMatch.KeyOf` hashes the place into a short text for the form of the web
  page.
- **D3 Gate per pull request.** A lock in the process around look, act and keep. Enough for the manager (one process) and for
  YAAR Web (one container); with separate workers (concept, later phase) the unique index is the second line and the store needs
  a reservation in the database.
- **D4 What the person saw.** `QueueItem.State` is what the page showed. A decision somebody else made since then is never
  changed unseen, whatever the reason field says; one's own may be.
- **D5 Comment and decision.** A YAAR comment on the pull request counts as posted only where no stored decision says posted:
  the comment of YAAR Web is written by the technical user, the decision belongs to the person.
- **D6 Fail closed.** Reading findings without an answer of Azure DevOps goes on with the stored decisions. Post, and leaving
  "posted", stop with the reason. After a comment was posted and the decision could not be stored, the next look finds the
  comment, so a second click posts nothing.
- **D7 Upgrade of the web database.** Columns `File`, `Line`, `Occurrence`, `HasPlace`; the unique index by number is dropped, one by
  place is made. `DecisionPlaces` fills old rows at the start from `reviews/history` (one review per commit). A row is filled only
  when the number still names the same rule there; otherwise `HasPlace` stays false and the row is history.
