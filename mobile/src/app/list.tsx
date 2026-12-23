import { router, Stack, useFocusEffect, useLocalSearchParams } from 'expo-router';
import { useCallback, useState } from 'react';
import { ActivityIndicator, Alert, FlatList, Pressable, StyleSheet, Text, View } from 'react-native';

import { myLists } from '@/features/lists/store';
import { api, type TrailListDetails, type TrailSummary } from '@/lib/api';
import { difficultyColor, difficultyLabel } from '@/lib/difficulty';
import { formatDistance } from '@/lib/format';
import { t, useLanguage } from '@/lib/i18n';
import { openProfile, showTrailOnMap } from '@/lib/navigation';
import { colors, shadow, themed, useThemeScheme } from '@/lib/theme';

type State =
  | { status: 'loading' }
  | { status: 'error'; message: string; notFound: boolean }
  | { status: 'ready'; details: TrailListDetails };

/** Liste ekranı modal; rotayı göstermek için hepsini kapatıp haritaya git. */
function openTrail(trailId: string) {
  router.dismissAll();
  showTrailOnMap(trailId);
}

/**
 * Bir rota listesi: adı, açıklaması ve rotaları. Benimse düzenle/sil, rotaya basılı tutunca listeden çıkar.
 * Başkasının gizli rotaları listede olsa da sunucu onları göndermez.
 */
export default function ListScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const { id } = useLocalSearchParams<{ id: string }>();
  const [state, setState] = useState<State>({ status: 'loading' });
  // Düzenleme ekranından dönünce yeni ad görünsün diye her odaklanmada tazele; "Tekrar dene" de bunu çağırır.
  const load = useCallback(() => {
    let cancelled = false;
    api
      .getList(id)
      .then((details) => !cancelled && setState({ status: 'ready', details }))
      .catch((e: unknown) => {
        if (cancelled) return;
        const notFound = typeof e === 'object' && e !== null && 'status' in e && e.status === 404;
        setState({
          status: 'error',
          message: e instanceof Error ? e.message : String(e),
          notFound,
        });
      });
    return () => {
      cancelled = true;
    };
  }, [id]);
  useFocusEffect(load);

  function confirmDelete(details: TrailListDetails) {
    Alert.alert(t.lists.deleteTitle, t.lists.deleteBody(details.list.title), [
      { text: t.common.cancel, style: 'cancel' },
      {
        text: t.common.delete,
        style: 'destructive',
        onPress: () =>
          api
            .deleteList(id)
            .then(() => {
              void myLists.reload();
              router.back();
            })
            .catch((e: Error) => Alert.alert(t.common.deleteFailed, e.message)),
      },
    ]);
  }

  function confirmRemove(trail: TrailSummary) {
    Alert.alert(trail.title, undefined, [
      { text: t.common.cancel, style: 'cancel' },
      { text: t.common.showOnMap, onPress: () => openTrail(trail.id) },
      {
        text: t.lists.removeTrail,
        style: 'destructive',
        onPress: () =>
          api
            .removeTrailFromList(id, trail.id)
            .then(() => {
              void myLists.reload();
              setState((s) =>
                s.status === 'ready'
                  ? {
                      status: 'ready',
                      details: {
                        ...s.details,
                        list: {
                          ...s.details.list,
                          trailCount: s.details.list.trailCount - 1,
                        },
                        trails: s.details.trails.filter((x) => x.id !== trail.id),
                      },
                    }
                  : s,
              );
            })
            .catch((e: Error) => Alert.alert(t.lists.saveFailed, e.message)),
      },
    ]);
  }

  const details = state.status === 'ready' ? state.details : null;

  return (
    <>
      <Stack.Screen options={{ title: details?.list.title ?? '' }} />
      {state.status === 'loading' && <ActivityIndicator style={styles.loading} color={colors.primary} />}
      {state.status === 'error' && (
        <View style={styles.center}>
          <Text style={styles.text}>{state.notFound ? t.lists.notFound : state.message}</Text>
          {!state.notFound && (
            <Pressable
              onPress={() => {
                setState({ status: 'loading' });
                load();
              }}
              hitSlop={8}
            >
              <Text style={styles.link}>{t.common.retry}</Text>
            </Pressable>
          )}
        </View>
      )}
      {details && (
        <FlatList
          style={styles.container}
          contentContainerStyle={styles.content}
          data={details.trails}
          keyExtractor={(trail) => trail.id}
          renderItem={({ item }) => (
            <TrailRow
              trail={item}
              onPress={() => openTrail(item.id)}
              onLongPress={details.isMine ? () => confirmRemove(item) : undefined}
            />
          )}
          ListHeaderComponent={
            <View style={styles.card}>
              <Text style={styles.title}>{details.list.title}</Text>
              <Text style={styles.muted}>
                {details.isMine ? (
                  t.lists.byYou
                ) : (
                  <Text
                    style={styles.ownerLink}
                    onPress={() => openProfile(details.list.ownerUserName)}
                    accessibilityRole="link"
                  >
                    {details.list.ownerUserName}
                  </Text>
                )}
                {` · ${t.lists.trailCount(details.list.trailCount)}`}
                {details.list.isPublic ? '' : ` · 🔒 ${t.common.private}`}
              </Text>
              {details.list.description ? <Text style={styles.text}>{details.list.description}</Text> : null}
              {details.isMine && (
                <View style={styles.actions}>
                  <Pressable
                    onPress={() => router.push({ pathname: '/edit-list', params: { id } })}
                    style={({ pressed }) => [styles.action, pressed && { opacity: 0.7 }]}
                    accessibilityRole="button"
                  >
                    <Text style={styles.actionText}>{t.common.edit}</Text>
                  </Pressable>
                  <Pressable
                    onPress={() => confirmDelete(details)}
                    style={({ pressed }) => [styles.action, pressed && { opacity: 0.7 }]}
                    accessibilityRole="button"
                  >
                    <Text style={[styles.actionText, styles.danger]}>{t.common.delete}</Text>
                  </Pressable>
                </View>
              )}
              {details.isMine && details.trails.length > 0 && <Text style={styles.hint}>{t.lists.removeHint}</Text>}
            </View>
          }
          ListEmptyComponent={
            <Text style={[styles.muted, styles.padded]}>{details.isMine ? t.lists.emptyMine : t.lists.empty}</Text>
          }
        />
      )}
    </>
  );
}

function TrailRow({
  trail,
  onPress,
  onLongPress,
}: {
  trail: TrailSummary;
  onPress: () => void;
  onLongPress?: () => void;
}) {
  return (
    <Pressable
      onPress={onPress}
      onLongPress={onLongPress}
      style={({ pressed }) => [styles.card, styles.row, pressed && { opacity: 0.7 }]}
      accessibilityRole="button"
      accessibilityLabel={t.history.showOnMapA11y(trail.title)}
    >
      <Text style={styles.rowTitle} numberOfLines={2}>
        {trail.isPlanned ? '📝 ' : ''}
        {trail.title}
      </Text>
      <Text style={styles.muted}>
        <Text
          style={{
            color: difficultyColor[trail.difficulty],
            fontWeight: '700',
          }}
        >
          {difficultyLabel[trail.difficulty]}
        </Text>
        {` · ${formatDistance(trail.distanceMeters)}`}
        {trail.hasElevation ? ` · ↑${Math.round(trail.elevationGainMeters)} m` : ''}
        {trail.ownerUserName ? ` · ${trail.ownerUserName}` : ''}
      </Text>
    </Pressable>
  );
}

const styles = themed(() =>
  StyleSheet.create({
    container: { flex: 1, backgroundColor: colors.background },
    content: { paddingBottom: 24 },
    loading: { marginTop: 32 },
    center: {
      flex: 1,
      alignItems: 'center',
      justifyContent: 'center',
      gap: 12,
      padding: 24,
      backgroundColor: colors.background,
    },
    card: {
      marginHorizontal: 12,
      marginTop: 12,
      padding: 14,
      borderRadius: 16,
      backgroundColor: colors.card,
      ...shadow(2),
      gap: 6,
    },
    title: { fontSize: 20, fontWeight: '700', color: colors.text },
    text: { fontSize: 15, color: colors.text, lineHeight: 21 },
    muted: { fontSize: 13, color: colors.muted },
    hint: { fontSize: 12, color: colors.muted },
    ownerLink: { color: colors.primaryDark, fontWeight: '600' },
    actions: { flexDirection: 'row', gap: 10, marginTop: 4 },
    action: {
      paddingHorizontal: 14,
      paddingVertical: 6,
      borderRadius: 16,
      borderWidth: 1,
      borderColor: colors.border,
    },
    actionText: { fontSize: 14, fontWeight: '600', color: colors.primaryDark },
    danger: { color: colors.danger },
    row: { gap: 4, marginTop: 8 },
    rowTitle: { fontSize: 16, fontWeight: '700', color: colors.text },
    padded: { marginHorizontal: 16, marginTop: 12 },
    link: { fontSize: 15, fontWeight: '700', color: colors.primaryDark },
  }),
);
