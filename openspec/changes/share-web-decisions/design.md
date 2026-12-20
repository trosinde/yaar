# Design: share-web-decisions

- **D1 The database stays the store of YAAR Web**, the branch is the exchange. A server without a reachable rule repository works as before.
- **D2 The id is stored before the push.** When the answer of a push is lost, the next one finds the same file there.
- **D3 Pages read the last known state** of the team and ask for a new one in the background, at most once a minute. A decision can be missing for
  that long; a finding is still never posted twice, because the comments on the pull request are read before posting.
- **D4 Person**: the user name of YAAR Web. Somebody who uses both clients appears as two people; single sign-on later solves that.
