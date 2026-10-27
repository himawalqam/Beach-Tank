const fs = require('node:fs');
const path = require('node:path');
const sharp = require('sharp');

async function main() {
  const root = path.resolve(__dirname, '../../..');
  const resource = path.join(root, 'Assets/Resources/BeachCoastalKit');
  fs.mkdirSync(resource, { recursive: true });
  await sharp(path.join(__dirname, 'icons.svg')).png().toFile(path.join(resource, 'Equipment.png'));
  const surface = '<svg xmlns="http://www.w3.org/2000/svg" width="32" height="32"><rect x="0" y="0" width="32" height="32" rx="4" fill="white"/></svg>';
  const outline = '<svg xmlns="http://www.w3.org/2000/svg" width="32" height="32"><rect x="0.5" y="0.5" width="31" height="31" rx="4" fill="white" stroke="#b7b8a8" stroke-width="1"/></svg>';
  await sharp(Buffer.from(surface)).png().toFile(path.join(resource, 'Surface.png'));
  await sharp(Buffer.from(outline)).png().toFile(path.join(resource, 'Outline.png'));
  console.log('Exported Equipment.png, Surface.png and Outline.png from editable vector sources.');
}

main().catch(error => { console.error(error); process.exitCode = 1; });
