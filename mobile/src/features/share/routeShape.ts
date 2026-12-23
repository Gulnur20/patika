// Paylaşım kartındaki rota çizimi: haritasız, sadece rotanın şekli. Saf hesap, testi routeShape.test.mjs'de.

export type Point = { x: number; y: number };

/** Çizimin sığacağı kutu (piksel) ve kenarlardan bırakılacak boşluk. */
export type Box = { width: number; height: number; padding: number };

export type RouteShape = {
  /** SVG <Path d="..."> için: "M x y L x y ...". Rota yoksa boş. */
  d: string;
  start: Point | null;
  end: Point | null;
};

/**
 * GeoJSON koordinatlarını ([boylam, enlem, ...]) kutuya sığdırır, en-boy oranını bozmadan ortalar.
 * Boylam derecesi kuzeye çıktıkça kısalır; cos(enlem) ile düzeltilmezse rota yatay olarak uzamış görünür.
 * Çok noktalı rotalar maxPoints'e seyreltilir (ilk ve son nokta hep kalır).
 */
export function routeShape(coords: number[][], box: Box, maxPoints = 400): RouteShape {
  if (coords.length < 2) return { d: '', start: null, end: null };

  const step = Math.ceil(coords.length / maxPoints);
  const kept = coords.filter((_, i) => i % step === 0 || i === coords.length - 1);

  let minLon = Infinity, maxLon = -Infinity, minLat = Infinity, maxLat = -Infinity;
  for (const [lon, lat] of kept) {
    minLon = Math.min(minLon, lon);
    maxLon = Math.max(maxLon, lon);
    minLat = Math.min(minLat, lat);
    maxLat = Math.max(maxLat, lat);
  }

  const kx = Math.cos((((minLat + maxLat) / 2) * Math.PI) / 180);
  const spanX = (maxLon - minLon) * kx;
  const spanY = maxLat - minLat;
  const w = box.width - 2 * box.padding;
  const h = box.height - 2 * box.padding;
  // Tek noktada duran bir kayıtta ölçek 0 olur: hepsi ortaya düşer.
  const scale = spanX === 0 && spanY === 0 ? 0 : Math.min(spanX > 0 ? w / spanX : Infinity, spanY > 0 ? h / spanY : Infinity);
  const offsetX = box.padding + (w - spanX * scale) / 2;
  const offsetY = box.padding + (h - spanY * scale) / 2;

  const round = (v: number) => Math.round(v * 10) / 10;
  const points = kept.map(([lon, lat]) => ({
    x: round(offsetX + (lon - minLon) * kx * scale),
    y: round(offsetY + (maxLat - lat) * scale), // ekranda y aşağı doğru artar, kuzey yukarıda kalsın
  }));

  const d = points.map((p, i) => `${i === 0 ? 'M' : 'L'}${p.x} ${p.y}`).join(' ');
  return { d, start: points[0], end: points[points.length - 1] };
}
