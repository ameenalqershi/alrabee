#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
PIN=b6284ebd55b33ca841f9f2f9acb15c4b1b3eeb73
if [[ ! -e ../FigmaToCode ]]; then
  git clone https://github.com/bernaferrari/FigmaToCode.git ../FigmaToCode
  git -C ../FigmaToCode checkout --detach "$PIN"
fi
test "$(git -C ../FigmaToCode rev-parse HEAD)" = "$PIN"
npm ci
(cd ../../design && node ../tools/exporter/decode-fig.mjs canvas.fig)
NODE_PATH="$PWD/node_modules" ./node_modules/.bin/esbuild export.mjs --bundle --platform=node --format=esm --alias:types=../FigmaToCode/packages/types/src/index.ts --outfile=export.bundle.mjs
node export.bundle.mjs

python3 bind-slots.py
