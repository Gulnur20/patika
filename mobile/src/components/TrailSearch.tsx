import { useEffect, useState } from 'react';
import { ActivityIndicator, Keyboard, Pressable, StyleSheet, Text, TextInput, View } from 'react-native';

import { api, type TrailSummary } from '@/lib/api';
import { difficultyColor, difficultyLabel } from '@/lib/difficulty';
import { formatDistance } from '@/lib/format';
import { t } from '@/lib/i18n';
import { colors, shadow, themed } from '@/lib/theme';

const MIN_CHARS = 2; // sunucunun kuralıyla aynı
const DEBOUNCE_MS = 300; // her harfte değil, yazmaya ara verince ara

/** Sonuç hangi arama metni için geldi: eski aramanın cevabı yenisinin üstüne yazılmasın. */
type Result =
  | { key: string; status: 'done'; items: TrailSummary[]; total: number }
  | { key: string; status: 'error'; message: string };

/**
 * İsimle rota arama kutusu. Türkçe karakter fark etmez ("mugla" → "Muğla"); sunucu küçük yazım
 * hatalarını da tolere eder. Bir sonuca dokununca onPick çağrılır ve kutu temizlenir.
 */
export function TrailSearch({
  near,
  onPick,
  onOpenChange,
}: {
  near: { latitude: number; longitude: number } | null;
  onPick: (trail: TrailSummary) => void;
  /** Sonuç listesi açılınca/kapanınca: ekran, listenin altında kalacak düğmeleri gizleyebilsin. */
  onOpenChange?: (open: boolean) => void;
}) {
  const [text, setText] = useState('');
  const [result, setResult] = useState<Result | null>(null);

  const query = text.trim();
  const active = query.length >= MIN_CHARS;
  const lat = near?.latitude;
  const lon = near?.longitude;

  useEffect(() => {
    onOpenChange?.(active);
  }, [active, onOpenChange]);

  useEffect(() => {
    if (!active) return;
    let cancelled = false;
    const timer = setTimeout(() => {
      api
        .searchByName(query, lat != null && lon != null ? { latitude: lat, longitude: lon } : undefined)
        .then((r) => !cancelled && setResult({ key: query, status: 'done', items: r.items, total: r.totalCount }))
        .catch((e: Error) => !cancelled && setResult({ key: query, status: 'error', message: e.message }));
    }, DEBOUNCE_MS);
    return () => {
      cancelled = true;
      clearTimeout(timer);
    };
  }, [query, active, lat, lon]);

  const current = active && result?.key === query ? result : null;

  function pick(trail: TrailSummary) {
    setText('');
    Keyboard.dismiss();
    onPick(trail);
  }

  return (
    <View style={styles.card}>
      <View style={styles.inputRow}>
        <Text style={styles.icon}>🔎</Text>
        <TextInput
          style={styles.input}
          value={text}
          onChangeText={setText}
          placeholder={t.search.placeholder}
          placeholderTextColor={colors.muted}
          returnKeyType="search"
          autoCorrect={false}
          accessibilityLabel={t.search.a11y}
        />
        {text.length > 0 && (
          <Pressable onPress={() => setText('')} hitSlop={12} accessibilityLabel={t.search.clear}>
            <Text style={styles.clear}>✕</Text>
          </Pressable>
        )}
      </View>

      {active && !current && <ActivityIndicator style={styles.status} size="small" color={colors.primary} />}
      {current?.status === 'error' && <Text style={[styles.status, styles.error]}>{current.message}</Text>}
      {current?.status === 'done' && current.items.length === 0 && (
        <Text style={[styles.status, styles.muted]}>{t.search.none(query)}</Text>
      )}
      {current?.status === 'done' &&
        current.items.map((trail) => (
          <Pressable key={trail.id} onPress={() => pick(trail)} style={styles.row} accessibilityRole="button">
            <Text style={styles.title} numberOfLines={1}>
              {trail.title}
            </Text>
            <Text style={styles.muted} numberOfLines={1}>
              <Text style={{ color: difficultyColor[trail.difficulty], fontWeight: '700' }}>{difficultyLabel[trail.difficulty]}</Text>
              {` · ${formatDistance(trail.distanceMeters)}`}
              {trail.distanceFromYouMeters != null ? ` · ${t.trail.away(formatDistance(trail.distanceFromYouMeters))}` : ''}
            </Text>
          </Pressable>
        ))}
      {current?.status === 'done' && current.total > current.items.length && (
        <Text style={[styles.status, styles.muted]}>
          {t.search.more(current.total, current.items.length)}
        </Text>
      )}
    </View>
  );
}

const styles = themed(() => StyleSheet.create({
  card: { backgroundColor: colors.card, borderRadius: 14, paddingHorizontal: 12, ...shadow(4) },
  inputRow: { flexDirection: 'row', alignItems: 'center', minHeight: 46 },
  icon: { fontSize: 15, marginRight: 8 },
  input: { flex: 1, fontSize: 16, color: colors.text, paddingVertical: 8 },
  clear: { fontSize: 16, color: colors.muted, paddingLeft: 8 },
  status: { paddingBottom: 12 },
  row: { paddingVertical: 10, borderTopWidth: 1, borderTopColor: colors.border },
  title: { fontSize: 15, fontWeight: '600', color: colors.text },
  muted: { fontSize: 13, color: colors.muted, marginTop: 2 },
  error: { fontSize: 13, color: colors.warning },
}));
