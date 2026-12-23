import { StyleSheet, Text, View } from 'react-native';
import Svg, { Circle, Defs, LinearGradient, Path, Rect, Stop } from 'react-native-svg';

import { routeShape } from '@/features/share/routeShape';
import type { TrailDetails } from '@/lib/api';
import { formatDistance, formatMinutes } from '@/lib/format';
import { locale, t } from '@/lib/i18n';

/**
 * Paylaşılacak kare kart: tema renginde zemin, rotanın beyaz çizimi, ad, tarih ve üç ölçü.
 * Resme dönüştürüldüğü için telefonun yazı büyütme ayarından etkilenmez (allowFontScaling=false):
 * her telefonda aynı görünsün, yazı taşmasın. Bütün ölçüler kartın boyuna oranla verildi.
 */
export function ShareCard({
  trail,
  coords,
  size,
  colors: [light, deep],
  mine,
}: {
  trail: TrailDetails;
  /** GeoJSON koordinatları: [boylam, enlem, ...] */
  coords: number[][];
  size: number;
  /** Zemin: açık ve koyu ton. */
  colors: [string, string];
  /** Kendi yürüyüşüm mü (alt yazı ve süre ona göre). */
  mine: boolean;
}) {
  const u = size / 100; // kartın %1'i
  const pad = 7 * u;
  const routeBox = { width: size - 2 * pad, height: 44 * u, padding: 3 * u };
  const shape = routeShape(coords, routeBox);

  const date = new Date(trail.createdAt).toLocaleDateString(locale(), { day: 'numeric', month: 'long', year: 'numeric' });
  const walked = mine && !trail.isPlanned && trail.durationSeconds != null;
  const stats = [
    { label: t.share.distance, value: formatDistance(trail.distanceMeters) },
    walked
      ? { label: t.share.duration, value: formatMinutes(trail.durationSeconds! / 60) }
      : { label: t.share.estimated, value: `~${formatMinutes(trail.estimatedMinutes)}` },
    ...(trail.hasElevation ? [{ label: t.share.climb, value: `${Math.round(trail.elevationGainMeters)} m` }] : []),
  ];

  const text = (fontSize: number, extra?: object) => [styles.text, { fontSize: fontSize * u }, extra];

  return (
    // Köşeler düz: yuvarlak olsa resmin köşeleri saydam kalır, WhatsApp onları siyah gösterir.
    <View style={{ width: size, height: size, padding: pad, overflow: 'hidden' }}>
      <Svg width={size} height={size} style={StyleSheet.absoluteFill}>
        <Defs>
          <LinearGradient id="bg" x1="0" y1="0" x2="1" y2="1">
            <Stop offset="0" stopColor={light} />
            <Stop offset="1" stopColor={deep} />
          </LinearGradient>
        </Defs>
        <Rect width={size} height={size} fill="url(#bg)" />
        {/* Hafif eş yükselti halkaları: dağ haritası havası, yazıyı bastırmayacak kadar soluk. */}
        {[30, 48, 66].map((r) => (
          <Circle key={r} cx={size * 0.92} cy={size * 0.1} r={r * u} stroke="#fff" strokeOpacity={0.07} strokeWidth={0.5 * u} fill="none" />
        ))}
      </Svg>

      <View style={styles.row}>
        <Text allowFontScaling={false} style={text(4, styles.brand)}>
          PATİKA
        </Text>
        <Text allowFontScaling={false} style={text(3.4, styles.soft)}>
          {trail.isPlanned ? t.share.planned : date}
        </Text>
      </View>
      <Text allowFontScaling={false} numberOfLines={2} style={text(6.4, [styles.title, { marginTop: 2 * u }])}>
        {trail.title}
      </Text>

      <Svg width={routeBox.width} height={routeBox.height} style={{ marginTop: 2 * u }}>
        {shape.d !== '' && (
          <>
            {/* Gölge: çizgi zeminden ayrılsın. */}
            <Path d={shape.d} stroke="#000" strokeOpacity={0.18} strokeWidth={2 * u} fill="none" strokeLinecap="round" strokeLinejoin="round" translateY={0.6 * u} />
            <Path d={shape.d} stroke="#fff" strokeWidth={1.2 * u} fill="none" strokeLinecap="round" strokeLinejoin="round" />
            {shape.start && <Circle cx={shape.start.x} cy={shape.start.y} r={1.8 * u} fill="#fff" stroke={deep} strokeWidth={0.8 * u} />}
            {shape.end && <Circle cx={shape.end.x} cy={shape.end.y} r={1.8 * u} fill={deep} stroke="#fff" strokeWidth={0.8 * u} />}
          </>
        )}
      </Svg>

      <View style={[styles.row, { marginTop: 'auto' }]}>
        {stats.map((s) => (
          <View key={s.label} style={styles.stat}>
            <Text allowFontScaling={false} style={text(6, styles.value)}>
              {s.value}
            </Text>
            <Text allowFontScaling={false} style={text(3.2, styles.soft)}>
              {s.label}
            </Text>
          </View>
        ))}
      </View>
      <Text allowFontScaling={false} style={text(3, [styles.soft, { marginTop: 3 * u }])}>
        🥾 {mine ? t.share.footerMine : t.share.footerOther}
      </Text>
    </View>
  );
}

const styles = StyleSheet.create({
  text: { color: '#fff' },
  row: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
  brand: { fontWeight: '800', letterSpacing: 3, opacity: 0.9 },
  soft: { opacity: 0.8 },
  title: { fontWeight: '800' },
  stat: { flex: 1 },
  value: { fontWeight: '800', fontVariant: ['tabular-nums'] },
});
