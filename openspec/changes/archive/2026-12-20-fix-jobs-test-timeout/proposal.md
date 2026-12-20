# Proposal: fix-jobs-test-timeout

## Why

The release of `v0.1.0-rc6` failed in its test step, while CI on the same commit was green. One test failed:
`JobsTests.Ring_is_filled_when_every_running_job_knows_its_amount_and_spins_otherwise` expected "2 running" and saw
"1 running". The test took 30.7 s: both jobs of the test waited at most 30 s for the test. On the busy release runner the
second job started late, the first job had already ended by its timeout, and the ring rightly counted one job. The
manager is right; the test depended on a clock.

## What Changes

- The jobs of the test wait for the test only, without a timeout. A `finally` releases them, so a failing test does not
  leave blocked threads behind.

## Impact

- Capability `manager-progress-ring`, only `tests/Yaar.Manager.Tests/JobsTests.cs`. No product code changes.
- Docs: not affected – nothing changes for users of YAAR.
