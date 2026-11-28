// Bundles src/ into a single self-contained HTML file: ../slash-arena.html
import { build } from 'esbuild';
import { readFileSync, writeFileSync } from 'fs';
const res = await build({ entryPoints: ['src/main.js'], bundle: true, minify: true, format: 'iife', target: 'es2020', write: false, legalComments: 'none' });
const js = res.outputFiles[0].text.replace(/<\/script/g, '<\\/script');
const html = readFileSync('src/index.html', 'utf8').replace('<!--BUNDLE-->', () => `<script>${js}</script>`);
writeFileSync('../slash-arena.html', html);
console.log('wrote ../slash-arena.html', (html.length / 1024).toFixed(0) + ' KB');
