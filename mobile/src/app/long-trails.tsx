import { router, useFocusEffect } from 'expo-router';
import { useCallback, useState } from 'react';
import { ActivityIndicator, FlatList, Pressable, StyleSheet, Text, View } from 'react-native';

import { ProgressBar } from '@/components/ProgressBar';
import { useAuth } from '@/features/auth/store';
import { progressRatio, sortByProgress, type LongTrail } from '@/features/longTrails/progress';
import { api } from '@/lib/api';
import { t, useLanguage } from '@/lib/i18n';
import { colors, shadow, themed, useThemeScheme } from '@/lib/theme';

type State = { status: 'loading' } | { status: 'error'; message: string } | { status: 'ready'; trails: LongTrail[] };

/** Uzun parkurlar: Likya Yolu, Efeler Yolu… Başladıklarım önce, ilerleme çubuğuyla. */
export default function LongTrailsScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const signedIn = useAuth().status === 'signedIn';
  const [state, setState] = useState<State>({ status: 'loading' });

  // Parkurun içinde etap işaretlenmiş olabilir: her dönüşte tazele.
  const load = useCallback(() => {
    let cancelled = false;
    api
      .listLongTrails()
      .then((trails) => !cancelled && setState({ status: 'ready', trails: sortByProgress(trails) }))
      .catch((e: Error) => {
        // Liste zaten ekrandaysa kalsın; internet bir an gitti diye silme.
        if (!cancelled) setState((s) => (s.status === 'ready' ? s : { status: 'error', message: e.message }));
      });
    return () => {
      cancelled = true;
    };
  }, []);
  useFocusEffect(load);

  if (state.status === 'loading') return <ActivityIndicator style={styles.loading} color={colors.primary} />;
  if (state.status === 'error')
    return (
      <View style={styles.center}>
        <Text style={styles.message}>{state.message}</Text>
        <Pressable
          onPress={() => {
            setState({ status: 'loading' });
            load();
          }}
          hitSlop={8}
          accessibilityRole="button"
        >
          <Text style={styles.link}>{t.common.retry}</Text>
        </Pressable>
      </View>
    );

  return (
    <FlatList
      style={styles.container}
      contentContainerStyle={styles.content}
      data={state.trails}
      keyExtractor={(trail) => trail.key}
      ListHeaderComponent={<Text style={styles.hint}>{signedIn ? t.longTrails.hint : t.longTrails.hintSignedOut}</Text>}
      ListEmptyComponent={<Text style={styles.hint}>{t.longTrails.empty}</Text>}
      renderItem={({ item }) => (
        <Pressable
          onPress={() => router.push({ pathname: '/long-trail', params: { key: item.key } })}
          style={({ pressed }) => [styles.card, pressed && { opacity: 0.7 }]}
          accessibilityRole="button"
        >
          <View style={styles.row}>
            <View style={styles.flex}>
              <Text style={styles.name}>{item.name}</Text>
              <Text style={styles.muted}>
                {t.longTrails.stages(item.stageCount)} · {Math.round(item.distanceMeters / 1000)} km
              </Text>
            </View>
            <Text style={styles.chevron}>›</Text>
          </View>
          {item.walkedStageCount > 0 && (
            <>
              <ProgressBar ratio={progressRatio(item)} />
              <Text style={styles.progress}>{t.longTrails.progress(item.walkedStageCount, item.stageCount)}</Text>
            </>
          )}
        </Pressable>
      )}
    />
  );
}

const styles = themed(() =>
  StyleSheet.create({
    container: { flex: 1, backgroundColor: colors.background },
    content: { padding: 12, gap: 10, paddingBottom: 32 },
    loading: { marginTop: 32 },
    center: { flex: 1, alignItems: 'center', justifyContent: 'center', gap: 12, padding: 24, backgroundColor: colors.background },
    message: { fontSize: 15, color: colors.text, textAlign: 'center' },
    link: { fontSize: 15, fontWeight: '700', color: colors.primaryDark },
    hint: { fontSize: 14, color: colors.muted, lineHeight: 20, paddingHorizontal: 4, paddingBottom: 2 },
    card: { padding: 14, borderRadius: 16, backgroundColor: colors.card, gap: 8, ...shadow(2) },
    row: { flexDirection: 'row', alignItems: 'center' },
    flex: { flex: 1, gap: 2 },
    name: { fontSize: 17, fontWeight: '700', color: colors.text },
    muted: { fontSize: 14, color: colors.muted },
    progress: { fontSize: 13, fontWeight: '600', color: colors.primaryDark },
    chevron: { fontSize: 24, color: colors.muted, marginLeft: 8 },
  }),
);
