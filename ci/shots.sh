#!/bin/bash
# Builds the Linux app, seeds sample data and takes screenshots. Everything it prints lands in ci/out/log.txt.
set -x
mkdir -p ci/out
exec > >(tee ci/out/log.txt) 2>&1

dotnet publish src/CoachSharp.Linux -c Release -r linux-x64 -o /tmp/app || exit 1
ls -l /tmp/app
dotnet run --project ci/Seed -c Release || exit 1
/tmp/app/CoachSharp --selftest || exit 1
xvfb-run -a -s "-screen 0 1240x820x24" bash ci/tour.sh
