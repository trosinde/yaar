#!/bin/sh
# Bare git repositories for the end-to-end tests of YAAR Web (change add-web-review): a code repository with pull request
# 42 (base on main, a swallowed exception on feature) and the demo rules as rule repository. Synthetic data only.
# Prints SOURCE_COMMIT=… and TARGET_COMMIT=… for the fake Azure DevOps.
set -eu
root=${1:-/tmp/yaar-e2e}
repo_root=$(cd "$(dirname "$0")/../.." && pwd)
work=$(mktemp -d)
rm -rf "$root"
mkdir -p "$root"
git_() { git -c user.name="YAAR Test" -c user.email="test@example.local" -c commit.gpgsign=false "$@"; }

git_ init --quiet -b main "$work/code"
printf 'demo\n' > "$work/code/README.md"
git_ -C "$work/code" add --all
git_ -C "$work/code" commit --quiet -m base
target=$(git -C "$work/code" rev-parse HEAD)
git_ -C "$work/code" checkout --quiet -b feature
mkdir -p "$work/code/src/Demo"
cat > "$work/code/src/Demo/OrderWorker.cs" <<'CODE'
namespace Demo;

public sealed class OrderWorker(IOrderQueue queue)
{
    public void ProcessNext()
    {
        try
        {
            queue.Dequeue().Process();
        }
        catch (InvalidOperationException)
        {
            // ignored
        }
    }
}
CODE
git_ -C "$work/code" add --all
git_ -C "$work/code" commit --quiet -m worker
source=$(git -C "$work/code" rev-parse HEAD)
git_ clone --quiet --bare "$work/code" "$root/code.git"
git -C "$root/code.git" config uploadpack.allowFilter true
git -C "$root/code.git" config uploadpack.allowAnySHA1InWant true

mkdir -p "$work/rules"
cp -R "$repo_root/demo/." "$work/rules/"
rm -rf "$work/rules/invalid"
git_ init --quiet -b main "$work/rules"
git_ -C "$work/rules" add --all
git_ -C "$work/rules" commit --quiet -m rules
git_ clone --quiet --bare "$work/rules" "$root/rules.git"

rm -rf "$work"
echo "SOURCE_COMMIT=$source"
echo "TARGET_COMMIT=$target"
