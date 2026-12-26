// Nét vẽ bìa khóa học kiểu "bản vẽ kỹ thuật" (giấy kẻ ô do CSS vẽ): một nét vẽ công trình (nhà, cầu giàn, vòm, mặt bằng, dầm)
// và đường ghi kích thước. Sinh cố định theo mã khóa học, gợi đến trường Xây dựng thay vì hoa văn chung chung.
export const INKS = ['#0b7a75', '#4b4fc4', '#2f6fb0', '#7a5c2e', '#3d5a6c', '#8a3f6e'];

function hash(text) {
  let h = 2166136261;
  for (const char of String(text)) {
    h ^= char.codePointAt(0);
    h = Math.imul(h, 16777619);
  }
  return h >>> 0;
}

function rand(seed) {
  let s = seed || 1;
  return () => {
    s ^= s << 13;
    s ^= s >>> 17;
    s ^= s << 5;
    return ((s >>> 0) % 1000) / 1000;
  };
}

export function courseInk(key) {
  return INKS[hash(key) % INKS.length];
}

function dimension(x1, x2, y, ink) {
  return `<g stroke="${ink}" stroke-width="0.8" opacity=".7"><path d="M${x1} ${y}H${x2}"/><path d="M${x1} ${y - 4}V${y + 4}M${x2} ${y - 4}V${y + 4}"/><path d="M${x1 - 3} ${y + 3}l6 -6M${x2 - 3} ${y + 3}l6 -6"/></g>`;
}

const DRAWINGS = [
  // Mặt đứng nhà nhiều tầng
  (ink, r) => {
    const floors = 3 + Math.floor(r() * 3),
      x = 190,
      w = 120,
      fh = 18,
      base = 128;
    let out = `<rect x="${x}" y="${base - floors * fh}" width="${w}" height="${floors * fh}"/>`;
    for (let f = 0; f < floors; f++)
      for (let c = 0; c < 5; c++)
        out += `<rect x="${x + 8 + c * 22}" y="${base - (f + 1) * fh + 5}" width="12" height="9"/>`;
    out += `<path d="M${x - 10} ${base - floors * fh}H${x + w + 10}"/>`;
    return out + dimension(x, x + w, base + 10, ink);
  },
  // Cầu giàn
  ink => {
    let out = '<path d="M150 112H350M150 82H350"/>';
    for (let i = 0; i <= 8; i++) {
      const x = 150 + i * 25;
      out += `<path d="M${x} 82V112"/>`;
      if (i < 8) out += `<path d="M${x} ${i % 2 ? 82 : 112}L${x + 25} ${i % 2 ? 112 : 82}"/>`;
    }
    out += '<path d="M150 112l-8 18h16zM350 112l-8 18h16z"/>';
    return out + dimension(150, 350, 138, ink);
  },
  // Vòm
  ink => {
    let out = '<path d="M160 125Q250 20 340 125"/><path d="M150 125H350"/>';
    for (let i = 1; i < 8; i++) {
      const x = 160 + i * 22.5,
        t = (x - 160) / 180,
        y = 125 - 4 * 52.5 * t * (1 - t);
      out += `<path d="M${x} ${y.toFixed(1)}V125"/>`;
    }
    return out + dimension(160, 340, 135, ink);
  },
  // Mặt bằng căn hộ
  (ink, r) => {
    const split = 220 + Math.floor(r() * 40);
    let out = '<rect x="170" y="30" width="160" height="92"/>';
    out += `<path d="M${split} 30V95M${split} 110V122M170 76H${split - 10}M${split} 70H330"/>`;
    out += `<path d="M${split} 95a15 15 0 0 1 15 15" stroke-dasharray="2 2"/>`;
    out += '<path d="M200 30v-4h30v4M285 122v4h25v-4"/>';
    return out + dimension(170, 330, 132, ink);
  },
  // Mặt cắt dầm chữ I
  ink => {
    let out = '<path d="M215 30h70v12h-29v62h29v12h-70v-12h29v-62h-29z"/>';
    out += '<path d="M150 70H200M300 70H350" stroke-dasharray="6 3 1 3"/>';
    out += '<path d="M250 20V130" stroke-dasharray="6 3 1 3"/>';
    return out + dimension(215, 285, 134, ink);
  },
];

export function coursePattern(key) {
  const h = hash(key);
  const ink = INKS[h % INKS.length];
  const draw = DRAWINGS[(h >>> 5) % DRAWINGS.length];
  const w = 360,
    hgt = 150;
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${hgt}" viewBox="0 0 ${w} ${hgt}"><g fill="none" stroke="${ink}" stroke-width="1.4" stroke-linejoin="round">${draw(ink, rand(h))}</g></svg>`;
  return `url("data:image/svg+xml,${encodeURIComponent(svg)}")`;
}

export function initials(name = '') {
  const words = String(name).trim().split(/\s+/).filter(Boolean);
  if (!words.length) return '?';
  const first = words[0][0],
    last = words.length > 1 ? words[words.length - 1][0] : '';
  return (first + last).toUpperCase();
}

// Tên người Việt: Họ là từ đầu, "Tên đệm và tên" là phần còn lại; Tên (để lọc theo chữ cái) là từ cuối.
export function splitName(fullName = '') {
  const words = String(fullName).trim().split(/\s+/).filter(Boolean);
  return {
    family: words[0] || '',
    given: words.slice(1).join(' '),
    last: words[words.length - 1] || '',
  };
}

export const VI_ALPHABET = [
  'A',
  'Ă',
  'Â',
  'B',
  'C',
  'D',
  'Đ',
  'E',
  'Ê',
  'G',
  'H',
  'I',
  'K',
  'L',
  'M',
  'N',
  'O',
  'Ô',
  'Ơ',
  'P',
  'Q',
  'R',
  'S',
  'T',
  'U',
  'Ư',
  'V',
  'X',
  'Y',
];

// Chữ cái đầu theo bảng chữ cái tiếng Việt: "Ánh" → "A", "Ấn" → "Â", "Đức" → "Đ".
export function viInitial(word = '') {
  const char = String(word).trim().charAt(0).toUpperCase();
  if (!char) return '';
  if (char === 'Đ') return 'Đ';
  const base = char.normalize('NFD');
  const letter = base.charAt(0);
  if (letter === 'A' && base.includes('\u0306')) return 'Ă';
  if (letter === 'A' && base.includes('\u0302')) return 'Â';
  if (letter === 'E' && base.includes('\u0302')) return 'Ê';
  if (letter === 'O' && base.includes('\u0302')) return 'Ô';
  if (letter === 'O' && base.includes('\u031B')) return 'Ơ';
  if (letter === 'U' && base.includes('\u031B')) return 'Ư';
  return letter;
}

// "18 ngày 17 giờ", "5 phút", "Chưa bao giờ" — như cột "Lần truy cập gần nhất" của Moodle.
export function sinceText(value, now = Date.now()) {
  if (!value) return 'Chưa bao giờ';
  const raw = String(value);
  const at = Date.parse(/Z|[+-]\d\d:?\d\d$/.test(raw) ? raw : `${raw}Z`);
  if (!Number.isFinite(at)) return 'Chưa bao giờ';
  let seconds = Math.max(0, Math.floor((now - at) / 1000));
  if (seconds < 60) return 'Vừa xong';
  const days = Math.floor(seconds / 86400);
  seconds -= days * 86400;
  const hours = Math.floor(seconds / 3600);
  const minutes = Math.floor((seconds - hours * 3600) / 60);
  if (days > 0) return hours ? `${days} ngày ${hours} giờ` : `${days} ngày`;
  if (hours > 0) return minutes ? `${hours} giờ ${minutes} phút` : `${hours} giờ`;
  return `${minutes} phút`;
}
