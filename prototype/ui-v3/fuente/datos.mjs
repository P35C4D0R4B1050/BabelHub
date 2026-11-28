// Datos ficticios del prototipo v3. Coherentes con la referencia de v0.1.3; nada de esto es real.
// Stock: vendible por sucursal (físico − reservado). Precios en soles.

export const sucursales = [
  { codigo: 'LIM', nombre: 'Lima Centro', region: 'Lima', contacto: '999 000 101' },
  { codigo: 'AQP', nombre: 'Arequipa', region: 'Arequipa', contacto: '999 000 102' },
  { codigo: 'CUS', nombre: 'Cusco', region: 'Cusco', contacto: '999 000 103' },
  { codigo: 'AYA', nombre: 'Ayacucho', region: 'Ayacucho', contacto: '999 000 104' },
  { codigo: 'TRU', nombre: 'Trujillo', region: 'La Libertad', contacto: '999 000 105' },
  { codigo: 'PIU', nombre: 'Piura', region: 'Piura', contacto: '999 000 106' }
];

const S = (lim, aqp, cus, aya, tru, piu) => ({ LIM: lim, AQP: aqp, CUS: cus, AYA: aya, TRU: tru, PIU: piu });

// lineas: el título partido como va en la portada ilustrada.
export const libros = [
  { id: 'los-rios-profundos', titulo: 'Los ríos profundos', lineas: ['Los ríos', 'profundos'], autor: 'José María Arguedas', editorial: 'Horizonte', categoria: 'Narrativa', motivo: 'rio',
    desc: 'Ernesto, un adolescente entre dos mundos, recorre Abancay y el Cusco en una novela esencial de la literatura andina.',
    impreso: { isbn: '9786123450021', precio: 42, stock: S(12, 4, 14, 7, 3, 0) }, digital: { isbn: '9786123451028', precio: 24.9, formato: 'EPUB' } },
  { id: 'trilce', titulo: 'Trilce', lineas: ['Trilce'], autor: 'César Vallejo', editorial: 'Peisa', categoria: 'Poesía', motivo: 'perfil',
    desc: 'El libro que rompió la poesía en castellano: setenta y siete poemas escritos entre la cárcel y la vanguardia.',
    impreso: { isbn: '9786123450038', precio: 38, stock: S(9, 2, 0, 5, 1, 2) }, digital: { isbn: '9786123451035', precio: 14.9, formato: 'EPUB' } },
  { id: 'aves-sin-nido', titulo: 'Aves sin nido', lineas: ['Aves', 'sin nido'], autor: 'Clorinda Matto de Turner', editorial: 'Escolar Andina', categoria: 'Escolar', motivo: 'sombrero',
    desc: 'Novela fundacional del indigenismo peruano, lectura habitual en el colegio.',
    impreso: { isbn: '9786123450045', precio: 29.9, stock: S(20, 8, 9, 15, 6, 5) }, digital: { isbn: '9786123451042', precio: 9.9, formato: 'PDF' } },
  { id: 'la-ciudad-y-los-perros', titulo: 'La ciudad y los perros', lineas: ['La ciudad', 'y los perros'], autor: 'Mario Vargas Llosa', editorial: 'Alfaguara', categoria: 'Narrativa', motivo: 'ciudad',
    desc: 'La vida en un colegio militar de Lima, retratada con crudeza y precisión.',
    impreso: { isbn: '9786123450052', precio: 64.9, stock: S(14, 6, 4, 0, 5, 3) }, digital: { isbn: '9786123451059', precio: 36.9, formato: 'EPUB' } },
  { id: 'tradiciones-peruanas', titulo: 'Tradiciones peruanas', lineas: ['Tradiciones', 'peruanas'], autor: 'Ricardo Palma', editorial: 'Peisa', categoria: 'Crónica', motivo: 'balcon',
    desc: 'Relatos breves que mezclan historia, humor y crónica de la Lima virreinal y republicana.',
    impreso: { isbn: '9786123450069', precio: 48.5, stock: S(2, 0, 1, 0, 0, 0) }, digital: { isbn: '9786123451066', precio: 19.9, formato: 'EPUB' } },
  { id: 'el-zorro-de-arriba', titulo: 'El zorro de arriba y el zorro de abajo', lineas: ['El zorro', 'de arriba', 'y el zorro', 'de abajo'], autor: 'José María Arguedas', editorial: 'Horizonte', categoria: 'Narrativa', motivo: 'zorro',
    desc: 'Chimbote, el puerto de la pesca y la migración, contado por voces que se cruzan con el diario de su autor.',
    impreso: { isbn: '9786123450076', precio: 59, stock: S(6, 2, 3, 4, 2, 1) }, digital: null },
  { id: 'pantaleon-y-las-visitadoras', titulo: 'Pantaleón y las visitadoras', lineas: ['Pantaleón', 'y las visitadoras'], autor: 'Mario Vargas Llosa', editorial: 'Alfaguara', categoria: 'Narrativa', motivo: 'selva',
    desc: 'Un capitán metódico recibe en la Amazonía la misión más absurda de su carrera.',
    impreso: { isbn: '9786123450083', precio: 54, stock: S(8, 3, 2, 2, 4, 6) }, digital: { isbn: '9786123451080', precio: 32.9, formato: 'EPUB' } },
  { id: 'los-heraldos-negros', titulo: 'Los heraldos negros', lineas: ['Los heraldos', 'negros'], autor: 'César Vallejo', editorial: 'Peisa', categoria: 'Poesía', motivo: 'luna',
    desc: 'El primer libro de poemas de Vallejo: dolor, fe y una voz inconfundible.',
    impreso: { isbn: '9786123450090', precio: 45, stock: S(7, 3, 4, 5, 2, 2) }, digital: { isbn: '9786123451097', precio: 12.9, formato: 'EPUB' } },
  { id: 'matalache', titulo: 'Matalaché', lineas: ['Matalaché'], autor: 'Enrique López Albújar', editorial: 'Peisa', categoria: 'Narrativa', motivo: 'palmeras',
    desc: 'Una novela del norte peruano sobre el amor imposible en una hacienda de Piura.',
    impreso: { isbn: '9786123450106', precio: 49, stock: S(5, 1, 0, 2, 6, 9) }, digital: null },
  { id: 'conversacion-en-la-catedral', titulo: 'Conversación en La Catedral', lineas: ['Conversación', 'en La Catedral'], autor: 'Mario Vargas Llosa', editorial: 'Alfaguara', categoria: 'Narrativa', motivo: 'laberinto',
    desc: 'Novela sobre el Perú de los años cincuenta: política, poder y desencanto contados en una larga conversación.',
    impreso: { isbn: '9786123450113', precio: 69.9, stock: S(21, 9, 4, 8, 8, 5) }, digital: { isbn: '9786123451110', precio: 39.9, formato: 'EPUB' } },
  { id: 'el-mundo-es-ancho-y-ajeno', titulo: 'El mundo es ancho y ajeno', lineas: ['El mundo', 'es ancho', 'y ajeno'], autor: 'Ciro Alegría', editorial: 'Peisa', categoria: 'Narrativa', motivo: 'condor',
    desc: 'La lucha de una comunidad indígena por su tierra en los Andes del norte.',
    impreso: { isbn: '9786123450120', precio: 54, stock: S(0, 0, 0, 0, 0, 0) }, digital: { isbn: '9786123451127', precio: 34.9, formato: 'EPUB' } },
  { id: 'aprende-csharp', titulo: 'Aprende C# con .NET', lineas: ['Aprende C#', 'con .NET'], autor: 'A. Quispe (ficticio)', editorial: 'Andes Tech', categoria: 'Técnico', motivo: 'rejilla',
    desc: 'Introducción práctica a C# y .NET con ejercicios pensados para estudiantes de Ingeniería de Sistemas.',
    impreso: { isbn: '9786123450137', precio: 89, stock: S(8, 5, 3, 9, 4, 2) }, digital: { isbn: '9786123451134', precio: 59, formato: 'PDF' } }
];

export const libro = (id) => libros.find((l) => l.id === id);
export const vendibleTotal = (l) => (l.impreso ? Object.values(l.impreso.stock).reduce((a, b) => a + b, 0) : 0);
export const sucursalesConStock = (l) => (l.impreso ? sucursales.filter((s) => l.impreso.stock[s.codigo] > 0) : []);
export const desde = (l) => Math.min(...[l.impreso?.precio, l.digital?.precio].filter((x) => x != null));
