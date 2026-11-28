// Portadas ilustradas propias del prototipo (SVG, 300 × 450). Formas geométricas dibujadas aquí, sin imágenes de terceros.
// Son imágenes, no interfaz: sus colores viven dentro de cada archivo, como pasaría con una portada real.
// El texto usa la serif del proyecto si está instalada y, si no, Georgia o la serif del sistema.

const SERIF = "'DM Serif Display', Georgia, 'Times New Roman', serif";

function azar(semilla) {
  let t = semilla >>> 0;
  return () => {
    t += 0x6d2b79f5;
    let r = Math.imul(t ^ (t >>> 15), t | 1);
    r ^= r + Math.imul(r ^ (r >>> 7), r | 61);
    return ((r ^ (r >>> 14)) >>> 0) / 4294967296;
  };
}

const semillaDe = (texto) => [...texto].reduce((a, c) => (a * 31 + c.charCodeAt(0)) >>> 0, 7);

// Cordillera: picos al azar entre y0 − amp y y0, cerrada por abajo
function cordillera(r, y0, amp, color, picos = 6) {
  const paso = 300 / picos;
  let d = `M0 ${y0 + r() * 10}`;
  for (let i = 0; i < picos; i++) {
    const xp = i * paso + paso * (0.3 + r() * 0.4);
    d += ` L${xp.toFixed(1)} ${(y0 - amp * (0.45 + r() * 0.55)).toFixed(1)}`;
    d += ` L${((i + 1) * paso).toFixed(1)} ${(y0 - amp * r() * 0.25).toFixed(1)}`;
  }
  return `<path d="${d} L300 450 L0 450 Z" fill="${color}"/>`;
}

// Textura de papel: puntos tenues
function grano(r, color, n = 90) {
  let s = '';
  for (let i = 0; i < n; i++) s += `<circle cx="${(r() * 300).toFixed(1)}" cy="${(r() * 450).toFixed(1)}" r="${(0.4 + r() * 0.9).toFixed(2)}"/>`;
  return `<g fill="${color}" opacity=".18">${s}</g>`;
}

const M = {
  rio(r) {
    return `<rect width="300" height="450" fill="#173E48"/>
      ${cordillera(r, 250, 110, '#4F9A98', 5)}${cordillera(r, 290, 110, '#E0A43A', 4)}${cordillera(r, 330, 100, '#D3712E', 5)}${cordillera(r, 370, 80, '#1F4F4C', 6)}
      <path d="M150 300 C 120 330, 230 350, 170 380 S 60 410, 130 450 L 205 450 C 150 420, 260 400, 210 378 S 160 335, 165 300 Z" fill="#F1E6CF"/>
      <path d="M150 330 C 175 345, 200 352, 186 372" stroke="#9FC9C6" stroke-width="3" fill="none"/>
      <g fill="#F1E6CF"><rect x="214" y="292" width="20" height="22"/><rect x="238" y="284" width="16" height="30"/><rect x="200" y="300" width="12" height="14"/></g>
      <g fill="#C9502E"><path d="M212 292 L224 282 L236 292 Z"/><path d="M236 284 L246 274 L256 284 Z"/></g>`;
  },
  perfil(r) {
    return `<rect width="300" height="450" fill="#F1E3C8"/>
      <rect x="0" y="170" width="300" height="280" fill="#D4502F"/>
      <path d="M120 170 L215 170 L230 250 L205 262 L218 300 L190 310 L196 350 L150 360 L140 450 L60 450 L80 330 L110 300 Z" fill="#1D1B1E"/>
      <path d="M150 200 L200 200 L205 240 L160 246 Z" fill="#F1E3C8"/>
      <path d="M0 330 L70 300 L60 450 L0 450 Z" fill="#1D1B1E"/>
      <path d="M230 250 L300 230 L300 330 L240 320 Z" fill="#F1E3C8"/>
      <rect x="196" y="350" width="104" height="100" fill="#8A2A1B"/>`;
  },
  sombrero(r) {
    return `<rect width="300" height="450" fill="#B9A6D6"/>
      ${cordillera(r, 300, 120, '#7B66AE', 4)}${cordillera(r, 340, 90, '#4B3B78', 5)}${cordillera(r, 390, 60, '#D67B3A', 6)}
      <g fill="#F1E6CF"><rect x="222" y="232" width="26" height="70"/><path d="M218 232 L235 205 L252 232 Z"/><rect x="214" y="270" width="42" height="34"/></g>
      <rect x="230" y="246" width="9" height="14" rx="4" fill="#4B3B78"/>
      <path d="M70 450 C 80 380, 100 340, 140 330 C 185 336, 210 380, 214 450 Z" fill="#B53D2C"/>
      <path d="M120 332 C 125 300, 160 300, 162 332 Z" fill="#2A2233"/>
      <ellipse cx="142" cy="300" rx="52" ry="9" fill="#2A2233"/>
      <path d="M118 300 C 120 272, 166 272, 168 300 Z" fill="#2A2233"/>
      <rect x="118" y="292" width="50" height="5" fill="#B53D2C"/>`;
  },
  ciudad(r) {
    let siluetas = '';
    for (let i = 0; i < 5; i++) {
      const x = 22 + i * 58;
      siluetas += `<circle cx="${x + 20}" cy="${348 - (i % 2) * 6}" r="17"/><path d="M${x} ${350 - (i % 2) * 6} h40 l-6 -8 h-28 z"/><path d="M${x - 6} 450 C ${x - 4} 390, ${x + 44} 390, ${x + 46} 450 Z"/>`;
    }
    return `<rect width="300" height="450" fill="#EFE4CF"/>
      <g fill="#9A958C"><rect x="150" y="200" width="120" height="160"/><rect x="200" y="170" width="60" height="40"/></g>
      <g fill="#EFE4CF"><rect x="165" y="220" width="16" height="22"/><rect x="195" y="220" width="16" height="22"/><rect x="225" y="220" width="16" height="22"/><rect x="165" y="260" width="16" height="22"/><rect x="195" y="260" width="16" height="22"/><rect x="225" y="260" width="16" height="22"/></g>
      <rect x="20" y="250" width="110" height="110" fill="#C9C1B3"/>
      <g fill="#262529">${siluetas}</g>`;
  },
  balcon(r) {
    let barras = '';
    for (let x = 62; x < 250; x += 16) barras += `<rect x="${x}" y="300" width="5" height="70"/>`;
    return `<rect width="300" height="450" fill="#E07A2C"/>
      <rect x="40" y="200" width="220" height="250" fill="#C9621F"/>
      <g fill="#3A2418"><rect x="40" y="290" width="220" height="12"/><rect x="40" y="368" width="220" height="10"/>${barras}
      <rect x="40" y="200" width="220" height="14"/><rect x="40" y="214" width="10" height="236"/><rect x="250" y="214" width="10" height="236"/>
      <path d="M70 214 h60 v76 h-60 z M170 214 h60 v76 h-60 z" fill="none" stroke="#3A2418" stroke-width="6"/>
      <rect x="244" y="150" width="6" height="70"/><path d="M226 150 h42 l-8 -26 h-26 z"/></g>
      <circle cx="247" cy="162" r="11" fill="#F6C95C"/>`;
  },
  zorro(r) {
    return `<rect width="300" height="450" fill="#123A40"/>
      <path d="M210 160 C 260 200, 250 260, 205 280 C 245 300, 255 340, 230 360" stroke="#F1E6CF" stroke-width="9" fill="none" stroke-linecap="round"/>
      <circle cx="207" cy="160" r="9" fill="#F1E6CF"/>
      <path d="M40 450 L60 360 L40 300 L70 320 L95 300 L100 340 L150 360 L190 340 L220 390 L180 400 L170 450 Z" fill="#D9643A"/>
      <path d="M180 450 L200 410 L230 420 L260 400 L265 450 Z" fill="#B54A2A"/>
      <path d="M95 300 L80 270 L110 296 Z M40 300 L35 268 L58 312 Z" fill="#D9643A"/>
      <circle cx="78" cy="330" r="4" fill="#123A40"/>`;
  },
  selva(r) {
    let hojas = '';
    for (let i = 0; i < 16; i++) {
      const x = r() * 300, y = 170 + r() * 280, rot = Math.round(r() * 180), c = i % 2 ? '#3E7A4B' : '#6FA35A';
      hojas += `<ellipse cx="${x.toFixed(0)}" cy="${y.toFixed(0)}" rx="${(30 + r() * 26).toFixed(0)}" ry="${(9 + r() * 6).toFixed(0)}" fill="${c}" transform="rotate(${rot} ${x.toFixed(0)} ${y.toFixed(0)})"/>`;
    }
    return `<rect width="300" height="450" fill="#1F3B2C"/>${hojas}
      <path d="M70 380 C 70 320, 230 320, 230 380 Z" fill="#7A7442"/>
      <path d="M50 390 C 110 400, 220 400, 255 372 L 240 398 C 200 418, 100 416, 50 402 Z" fill="#4F4B2A"/>
      <rect x="70" y="372" width="160" height="12" fill="#3A3720"/>
      <circle cx="150" cy="350" r="13" fill="#E3B84A"/><circle cx="150" cy="350" r="6" fill="#7A7442"/>`;
  },
  luna(r) {
    return `<rect width="300" height="450" fill="#1E1C33"/>
      <circle cx="215" cy="215" r="44" fill="#F1E6CF"/>
      <path d="M0 300 L120 250 L150 330 L60 360 L110 450 L0 450 Z" fill="#8B6BB8"/>
      <path d="M150 330 L300 280 L300 390 L190 420 L200 450 L110 450 L60 360 Z" fill="#0F0E1B"/>
      <path d="M190 420 L300 390 L300 450 L200 450 Z" fill="#6B5296"/>`;
  },
  palmeras(r) {
    const palma = (x, h) => `<path d="M${x} 450 C ${x + 4} ${450 - h * 0.5}, ${x - 8} ${450 - h * 0.8}, ${x + 2} ${450 - h}" stroke="#2A2622" stroke-width="7" fill="none"/>
      <g fill="#2A2622" transform="translate(${x + 2} ${450 - h})"><path d="M0 0 C -30 -14 -52 4 -60 20 C -36 6 -18 4 0 0Z"/><path d="M0 0 C 30 -16 54 0 62 18 C 38 4 18 4 0 0Z"/><path d="M0 0 C -12 -30 -36 -36 -50 -30 C -28 -24 -12 -14 0 0Z"/><path d="M0 0 C 14 -32 38 -36 52 -28 C 30 -22 14 -12 0 0Z"/></g>`;
    return `<rect width="300" height="450" fill="#E8A33A"/>
      <circle cx="150" cy="300" r="60" fill="#F3C969"/>
      <rect y="330" width="300" height="120" fill="#C9702E"/>
      <path d="M180 340 h70 v40 h-70 z" fill="#3A2A20"/><path d="M170 342 L215 310 L262 342 Z" fill="#2A2622"/>
      ${palma(60, 230)}${palma(110, 170)}${palma(250, 200)}`;
  },
  laberinto(r) {
    return `<rect width="300" height="450" fill="#172554"/>
      <path d="M40 450 V190 H260 V420 H80 V230 H220 V380 H120 V270 H180 V340 H150" fill="none" stroke="#FF665A" stroke-width="14" stroke-linejoin="miter"/>
      <circle cx="150" cy="340" r="7" fill="#F5EBD8"/>`;
  },
  condor(r) {
    return `<rect width="300" height="450" fill="#DCC9A3"/>
      ${cordillera(r, 330, 130, '#8E6B4A', 4)}${cordillera(r, 380, 90, '#5E4632', 5)}${cordillera(r, 420, 50, '#3B6E4E', 6)}
      <path d="M150 220 C 120 200, 80 196, 40 210 C 80 214, 110 224, 140 240 L150 250 L160 240 C 190 224, 220 214, 260 210 C 220 196, 180 200, 150 220 Z" fill="#1F1B18"/>
      <circle cx="150" cy="224" r="5" fill="#F1E6CF"/>`;
  },
  rejilla(r) {
    let s = '';
    for (let i = 0; i < 6; i++) for (let j = 0; j < 7; j++) {
      const v = r();
      s += `<rect x="${24 + i * 44}" y="${150 + j * 42}" width="34" height="32" rx="3" fill="${v > 0.7 ? '#FF665A' : v > 0.45 ? '#F5EBD8' : 'none'}" stroke="#F5EBD8" stroke-width="2"/>`;
    }
    return `<rect width="300" height="450" fill="#0F1A3D"/>${s}`;
  }
};

// Colores del bloque de título según el motivo: [fondo de la franja o «none», color del texto]
const TEXTO = {
  rio: ['none', '#F1E6CF'], perfil: ['none', '#1D1B1E'], sombrero: ['none', '#2A2233'], ciudad: ['none', '#1D1B1E'],
  balcon: ['none', '#2A1A10'], zorro: ['none', '#F1E6CF'], selva: ['none', '#F1E6CF'], luna: ['none', '#F1E6CF'],
  palmeras: ['none', '#2A1A10'], laberinto: ['none', '#F5EBD8'], condor: ['none', '#2A1F16'], rejilla: ['none', '#F5EBD8']
};

export function portadaSvg(l) {
  const r = azar(semillaDe(l.id));
  const [, tinta] = TEXTO[l.motivo];
  const n = l.lineas.length;
  const tam = n >= 4 ? 30 : n === 3 ? 34 : l.lineas.some((x) => x.length > 13) ? 34 : 42;
  const titulo = l.lineas.map((t, i) => `<tspan x="26" y="${58 + i * tam * 0.98}">${t}</tspan>`).join('');
  const yAutor = 58 + n * tam * 0.98 + 6;
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 300 450" width="300" height="450">
${M[l.motivo](r)}
${grano(r, tinta)}
<text font-family="${SERIF}" font-size="${tam}" fill="${tinta}" letter-spacing="-0.5">${titulo}</text>
<text x="26" y="${yAutor.toFixed(0)}" font-family="${SERIF}" font-size="17" fill="${tinta}" opacity=".92">${l.autor}</text>
</svg>
`;
}
