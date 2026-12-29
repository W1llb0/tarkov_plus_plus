#!/bin/sh
set -eu
cd "$(dirname "$0")"
./node_modules/.bin/esbuild scene.js --bundle --format=esm --minify --outfile=../../mini/scene.js
