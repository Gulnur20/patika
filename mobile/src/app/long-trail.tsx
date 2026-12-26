import { router, Stack, useFocusEffect, useLocalSearchParams } from 'expo-router';
import { useCallback, useState } from 'react';
import { ActivityIndicator, Alert, FlatList, Pressable, StyleSheet, Text, View } from 'react-native';

import { ProgressBar } from '@/components/ProgressBar';
import { useAuth } from '@/features/auth/store';
import { nextStage, progressRatio, withWalked } from '@/features/longTrails/progress';
import { api, type LongTrailDetails, type LongTrailStage } from '@/lib/api';
import { difficultyColor, difficultyLabel } from '@/lib/difficulty';
import { formatDistance } from '@/lib/format';
import { t, useLanguage } from '@/lib/i18n';
import { showTrailOnMap } from '@/lib/navigation';
import { colors, shadow, themed, useThemeScheme } from '@/lib/theme';

type State = { status: 'loading' } | { status: 'error'; message: string } | { status: 'ready'; details: LongTrailDetails };

/** Bu ekran modal; etabı göstermek için hepsini kapatıp haritaya git. */
function openStage(stage: LongTrailStage) {
  router.dismissAll();
  showTrailOnMap(stage.trailId);
}

const stageName = (stage: LongTrailStage) =>
  t.longTrails.stage(stage.number) + (stage.part ? ` (${stage.part})` : '');

/**
 * Bir parkurun etapları sırayla. Yürünen etap ✓ olur: yürüyüş kaydedilince kendiliğinden, uygulamadan önce
 * yürünenler için soldaki daireye dokunarak.
 */
export default function LongTrailScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const { key } = useLocalSearchParams<{ key: string }>();
  const signedIn = useAuth().status === 'signedIn';
  const [state, setState] = useState<State>({ status: 'loading' });

  const load = useCallback(() => {
    let cancelled = false;
    api
      .getLongTrail(key)
      .then((details) => !cancelled && setState({ status: 'ready', details }))
      .catch((e: Error) => {
        if (!cancelled) setState((s) => (s.status === 'ready' ? s : { status: 'error', message: e.message }));
      });
    return () => {
      cancelled = true;
    };
  }, [key]);
  useFocusEffect(load); // giriş ekranından dönünce işaretler gelsin

  function setWalked(trailId: string, walkedAt: string | null) {
    setState((s) => (s.status === 'ready' ? { status: 'ready', details: withWalked(s.details, trailId, walkedAt) } : s));
  }

  /** İşaret hemen değişir; sunucu kabul etmezse geri alınır. */
  async function toggle(stage: LongTrailStage) {
    if (!signedIn) {
      router.push('/login');
      return;
    }
    const next = stage.walkedAt ? null : new Date().toISOString();
    setWalked(stage.trailId, next);
    try {
      await (next ? api.markStageWalked(stage.trailId) : api.unmarkStageWalked(stage.trailId));
    } catch (e) {
      setWalked(stage.trailId, stage.walkedAt);
      Alert.alert(t.longTrails.markFailed, e instanceof Error ? e.message : String(e));
    }
  }

  const details = state.status === 'ready' ? state.details : null;
  const trail = details?.trail;
  const next = details ? nextStage(details.stages) : null;

  return (
    <>
      <Stack.Screen options={{ title: trail?.name ?? '' }} />
      {state.status === 'loading' && <ActivityIndicator style={styles.loading} color={colors.primary} />}
      {state.status === 'error' && (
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
      )}
      {details && trail && (
        <FlatList
          style={styles.container}
          contentContainerStyle={styles.content}
          data={details.stages}
          keyExtractor={(stage) => stage.trailId}
          ListHeaderComponent={
            <View style={styles.card}>
              <Text style={styles.big}>{t.longTrails.progress(trail.walkedStageCount, trail.stageCount)}</Text>
              <ProgressBar ratio={progressRatio(trail)} />
              <Text style={styles.muted}>
                {t.longTrails.distance(Math.round(trail.walkedDistanceMeters / 1000), Math.round(trail.distanceMeters / 1000))}
              </Text>
              {next ? (
                <Pressable
                  onPress={() => openStage(next)}
                  style={({ pressed }) => [styles.next, pressed && { opacity: 0.85 }]}
                  accessibilityRole="button"
                >
                  <Text style={styles.nextText} numberOfLines={1}>
                    {t.longTrails.next(stageName(next))}
                  </Text>
                </Pressable>
              ) : (
                <Text style={styles.done}>{t.longTrails.finished}</Text>
              )}
              <Text style={styles.hint}>{t.longTrails.markHint}</Text>
            </View>
          }
          renderItem={({ item }) => (
            <View style={styles.stage}>
              <Pressable
                onPress={() => void toggle(item)}
                hitSlop={8}
                style={[styles.check, item.walkedAt != null && styles.checked]}
                accessibilityRole="checkbox"
                accessibilityState={{ checked: item.walkedAt != null }}
                accessibilityLabel={t.longTrails.markA11y(stageName(item))}
              >
                <Text style={styles.checkText}>{item.walkedAt ? '✓' : ''}</Text>
              </Pressable>
              <Pressable
                onPress={() => openStage(item)}
                style={({ pressed }) => [styles.stageBody, pressed && { opacity: 0.6 }]}
                accessibilityRole="button"
                accessibilityLabel={t.history.showOnMapA11y(item.title)}
              >
                <View style={styles.flex}>
                  <Text style={styles.stageTitle}>{stageName(item)}</Text>
                  {item.label && <Text style={styles.label}>{item.label}</Text>}
                  <Text style={styles.muted}>
                    <Text style={{ color: difficultyColor[item.difficulty], fontWeight: '700' }}>
                      {difficultyLabel[item.difficulty]}
                    </Text>
                    {` · ${formatDistance(item.distanceMeters)}`}
                    {item.hasElevation ? ` · ↑${Math.round(item.elevationGainMeters)} m` : ''}
                  </Text>
                </View>
                <Text style={styles.chevron}>›</Text>
              </Pressable>
            </View>
          )}
        />
      )}
    </>
  );
}

const styles = themed(() =>
  StyleSheet.create({
    container: { flex: 1, backgroundColor: colors.background },
    content: { padding: 12, gap: 8, paddingBottom: 32 },
    loading: { marginTop: 32 },
    center: { flex: 1, alignItems: 'center', justifyContent: 'center', gap: 12, padding: 24, backgroundColor: colors.background },
    message: { fontSize: 15, color: colors.text, textAlign: 'center' },
    link: { fontSize: 15, fontWeight: '700', color: colors.primaryDark },
    card: { padding: 16, borderRadius: 16, backgroundColor: colors.card, gap: 10, marginBottom: 4, ...shadow(2) },
    big: { fontSize: 20, fontWeight: '800', color: colors.text },
    muted: { fontSize: 14, color: colors.muted },
    hint: { fontSize: 13, color: colors.muted, lineHeight: 18 },
    done: { fontSize: 15, fontWeight: '700', color: colors.primaryDark },
    next: { height: 44, borderRadius: 22, backgroundColor: colors.primary, alignItems: 'center', justifyContent: 'center', paddingHorizontal: 16 },
    nextText: { fontSize: 15, fontWeight: '700', color: colors.onPrimary },
    stage: { flexDirection: 'row', alignItems: 'center', gap: 12, paddingHorizontal: 14, borderRadius: 14, backgroundColor: colors.card, ...shadow(1) },
    check: { width: 30, height: 30, borderRadius: 15, borderWidth: 2, borderColor: colors.muted, alignItems: 'center', justifyContent: 'center' },
    checked: { backgroundColor: colors.primary, borderColor: colors.primary },
    checkText: { color: colors.onPrimary, fontSize: 16, fontWeight: '800' },
    stageBody: { flex: 1, flexDirection: 'row', alignItems: 'center', paddingVertical: 12 },
    flex: { flex: 1, gap: 2 },
    stageTitle: { fontSize: 16, fontWeight: '700', color: colors.text },
    label: { fontSize: 14, color: colors.text },
    chevron: { fontSize: 24, color: colors.muted, marginLeft: 8 },
  }),
);
