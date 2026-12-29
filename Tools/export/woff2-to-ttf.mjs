// Unpacks a WOFF2 font to TTF: node woff2-to-ttf.mjs in.woff2 out.ttf
import { readFileSync, writeFileSync } from 'node:fs';
import { brotliDecompressSync } from 'node:zlib';

const TAGS = 'cmap head hhea hmtx maxp name OS/2 post cvt fpgm glyf loca prep CFF VORG EBDT EBLC gasp hdmx kern LTSH PCLT VDMX vhea vmtx BASE GDEF GPOS GSUB EBSC JSTF MATH CBDT CBLC COLR CPAL SVG sbix acnt avar bdat bloc bsln cvar fdsc feat fmtx fvar gvar hsty just lcar mort morx opbd prop trak Zapf Silf Glat Gloc Feat Sill'.split(' ').map((t) => t.padEnd(4));
class Reader {
  constructor(b, p = 0) { this.b = b; this.p = p; }
  u8() { return this.b[this.p++]; }
  u16() { this.p += 2; return this.b.readUInt16BE(this.p - 2); }
  i16() { this.p += 2; return this.b.readInt16BE(this.p - 2); }
  u32() { this.p += 4; return this.b.readUInt32BE(this.p - 4); }
  take(n) { this.p += n; return this.b.subarray(this.p - n, this.p); }
  base128() { let v = 0; for (let i = 0; i < 5; i++) { const c = this.u8(); v = v * 128 + (c & 127); if (!(c & 128)) return v; } throw new Error('bad length'); }
  short255() { const c = this.u8(); return c === 253 ? this.u16() : c === 255 ? this.u8() + 253 : c === 254 ? this.u8() + 506 : c; }
}
const u16 = (v) => { const b = Buffer.alloc(2); b.writeUInt16BE(v & 0xffff); return b; };
const u32 = (v) => { const b = Buffer.alloc(4); b.writeUInt32BE(v >>> 0); return b; };
const pad = (b) => Buffer.concat([b, Buffer.alloc((4 - (b.length % 4)) % 4)]);

const file = readFileSync(process.argv[2]), head = new Reader(file);
if (head.take(4).toString() !== 'wOF2') throw new Error('not a WOFF2 file');
const flavor = head.u32(); head.u32();
const count = head.u16(); head.u16(); head.u32();
const packed = head.u32(); head.p = 48;
const tables = [];
for (let i = 0; i < count; i++) {
  const f = head.u8(), tag = (f & 63) === 63 ? head.take(4).toString() : TAGS[f & 63], version = f >> 6, size = head.base128();
  const changed = tag === 'glyf' || tag === 'loca' ? version === 0 : version !== 0;
  tables.push({ tag, changed, length: changed ? head.base128() : size });
}
const body = new Reader(brotliDecompressSync(file.subarray(head.p, head.p + packed)));
const data = new Map(); for (const t of tables) data.set(t.tag, { ...t, bytes: Buffer.from(body.take(t.length)) });

const xMin = [];
if (data.get('glyf').changed) {
  const r = new Reader(data.get('glyf').bytes); r.u16(); r.u16();
  const n = r.u16(), format = r.u16(), sizes = Array.from({ length: 7 }, () => r.u32());
  const [contours, points, flags, glyph, composite, box, code] = sizes.map((s) => new Reader(r.take(s)));
  const bitmap = box.take(4 * ((n + 31) >> 5)), out = [], loca = [0]; let at = 0;
  for (let g = 0; g < n; g++) {
    const nc = contours.i16(), hasBox = bitmap[g >> 3] & (0x80 >> (g & 7)); let made = Buffer.alloc(0); xMin[g] = 0;
    if (nc === -1) {
      const start = composite.p; let more = true, instructions = false;
      while (more) { const f = composite.u16(); composite.u16(); composite.take((f & 1 ? 4 : 2) + (f & 8 ? 2 : f & 64 ? 4 : f & 128 ? 8 : 0)); instructions ||= !!(f & 256); more = !!(f & 32); }
      const parts = composite.b.subarray(start, composite.p), bounds = box.take(8), len = instructions ? glyph.short255() : 0;
      xMin[g] = bounds.readInt16BE(0);
      made = Buffer.concat([u16(nc), bounds, parts, ...(instructions ? [u16(len), code.take(len)] : [])]);
    } else if (nc > 0) {
      const ends = []; let total = 0; for (let c = 0; c < nc; c++) { total += points.short255(); ends.push(total - 1); }
      const on = [], xs = [], ys = []; let x = 0, y = 0; const s = (f, v) => (f & 1 ? v : -v);
      for (let i = 0; i < total; i++) {
        const raw = flags.u8(), f = raw & 127, b = () => glyph.u8(); let dx = 0, dy = 0; on.push(!(raw >> 7));
        if (f < 10) dy = s(f, ((f & 14) << 7) + b());
        else if (f < 20) dx = s(f, (((f - 10) & 14) << 7) + b());
        else if (f < 84) { const k = f - 20, v = b(); dx = s(f, 1 + (k & 0x30) + (v >> 4)); dy = s(f >> 1, 1 + ((k & 0x0c) << 2) + (v & 15)); }
        else if (f < 120) { const k = f - 84; dx = s(f, 1 + (Math.floor(k / 12) << 8) + b()); dy = s(f >> 1, 1 + (((k % 12) >> 2) << 8) + b()); }
        else if (f < 124) { const p = b(), q = b(); dx = s(f, (p << 4) + (q >> 4)); dy = s(f >> 1, ((q & 15) << 8) + b()); }
        else { dx = s(f, (b() << 8) + b()); dy = s(f >> 1, (b() << 8) + b()); }
        x += dx; y += dy; xs.push(x); ys.push(y);
      }
      const len = glyph.short255(), bounds = hasBox ? box.take(8) : Buffer.concat([Math.min(...xs), Math.min(...ys), Math.max(...xs), Math.max(...ys)].map(u16));
      xMin[g] = bounds.readInt16BE(0);
      const delta = (list) => list.map((v, i) => u16(v - (i ? list[i - 1] : 0)));
      made = Buffer.concat([u16(nc), bounds, ...ends.map(u16), u16(len), code.take(len), Buffer.from(on.map((v) => (v ? 1 : 0))), ...delta(xs), ...delta(ys)]);
    }
    made = pad(made); out.push(made); at += made.length; loca.push(at);
  }
  data.get('glyf').bytes = Buffer.concat(out);
  const long = at > 0x1fffe || format === 1;
  data.get('loca').bytes = Buffer.concat(loca.map((o) => (long ? u32(o) : u16(o / 2))));
  data.get('head').bytes.writeInt16BE(long ? 1 : 0, 50);
}
if (data.get('hmtx').changed) {
  const n = data.get('maxp').bytes.readUInt16BE(4), wide = data.get('hhea').bytes.readUInt16BE(34), r = new Reader(data.get('hmtx').bytes), f = r.u8();
  const advance = Array.from({ length: wide }, () => r.u16());
  const lsb = f & 1 ? null : Array.from({ length: wide }, () => r.i16()), rest = f & 2 ? null : Array.from({ length: n - wide }, () => r.i16());
  const parts = []; for (let g = 0; g < n; g++) { if (g < wide) parts.push(u16(advance[g])); parts.push(u16((g < wide ? lsb?.[g] : rest?.[g - wide]) ?? xMin[g])); }
  data.get('hmtx').bytes = Buffer.concat(parts);
}
const sum = (b) => { let s = 0; for (let i = 0; i < b.length; i += 4) s = (s + b.readUInt32BE(i)) >>> 0; return s; };
data.get('head').bytes.writeUInt32BE(0, 8);
const sorted = [...data.values()].sort((a, b) => (a.tag < b.tag ? -1 : 1)), power = 2 ** Math.floor(Math.log2(count)); let at = 12 + 16 * count;
const directory = [u32(flavor), u16(count), u16(power * 16), u16(Math.log2(power)), u16((count - power) * 16)], bodies = [];
for (const t of sorted) { const p = pad(t.bytes); directory.push(Buffer.from(t.tag), u32(sum(p)), u32(at), u32(t.bytes.length)); t.at = at; at += p.length; bodies.push(p); }
const font = Buffer.concat([...directory, ...bodies]);
font.writeUInt32BE((0xb1b0afba - sum(font)) >>> 0, data.get('head').at + 8);
writeFileSync(process.argv[3], font);
