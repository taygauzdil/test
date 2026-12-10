// Inlines three.min.js into src.html -> ../tank-duel.html (single self-contained file).
// Usage: node tank-duel/build.js [path/to/three.min.js]   (defaults to node_modules/three/build/three.min.js)
const fs = require('fs'), path = require('path');
const threePath = process.argv[2] || path.join(__dirname, 'node_modules/three/build/three.min.js');
const src = fs.readFileSync(path.join(__dirname, 'src.html'), 'utf8');
const three = fs.readFileSync(threePath, 'utf8').replace(/<\/script/gi, '<\\/script');
const tag = '<script src="three.min.js"></script>';
if (!src.includes(tag)) throw new Error('three.js script tag not found in src.html');
const out = src.replace(tag, () => '<script>/* three.js r160 (MIT) */\n' + three + '\n</script>');
fs.writeFileSync(path.join(__dirname, '..', 'tank-duel.html'), out);
console.log('wrote tank-duel.html', (out.length / 1024).toFixed(0) + ' KB');
