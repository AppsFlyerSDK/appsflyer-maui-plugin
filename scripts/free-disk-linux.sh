#!/usr/bin/env bash
# Frees ~25 GB on ubuntu-latest before the Android emulator job. Without it the
# emulator FATALs ("Not enough space to create userdata partition") and the
# emulator-runner action polls a dead device until its boot timeout.
# rm -rf only: apt-get purge of large packages can drop X11 libs the emulator needs.
set -euo pipefail
df -h /
sudo rm -rf \
  /usr/share/dotnet \
  /usr/local/lib/android/sdk/ndk \
  /usr/local/.ghcup /opt/ghc \
  /usr/share/swift \
  /usr/local/share/boost \
  /opt/hostedtoolcache/CodeQL
sudo docker image prune --all --force >/dev/null || true
df -h /
