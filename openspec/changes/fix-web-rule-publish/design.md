# Design: fix-web-rule-publish

- **D1 Rebase instead of fast-forward, only here.** Nobody opens the rule folder of YAAR Web in an editor, so its commits may be put
  on a new base. Tracked changes are committed first; a rebase with unstaged changes would need a stash, and a stash that does
  not apply is work that silently disappears.
- **D2 What was published is marked** by the local branch `yaar-published`. Once its files are on the rule branch with the same content,
  the next update replays only what came later. Without it, "release as observe", publish, "release as released" would
  conflict with itself on the status line, because the pull request arrives as one squashed commit.
- **D3 Conflict changes nothing.** The rebase is ended and the folder is as before; `RuleConflictException` names the files. A rebase
  left behind by a stopped container is ended at the next update.
- **D4 Take the rule branch** keeps the server's commits in `yaar-kept/<time>` and resets to the branch. Solving line by line in the
  browser is not worth a page: the releases are made again with one click.
- **D5 Wait ten seconds** for the pull request, because the page waits with it; after that the page says that it is open. The next
  update takes its result.
