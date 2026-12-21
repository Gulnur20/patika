import * as Location from 'expo-location';
import { router, useLocalSearchParams } from 'expo-router';
import { useState } from 'react';
import {
  ActivityIndicator,
  Alert,
  KeyboardAvoidingView,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  TextInput,
  View,
} from 'react-native';

import { FormError, PrimaryButton } from '@/components/FormField';
import { useAuth } from '@/features/auth/store';
import {
  CONDITION_TYPES,
  conditionEmoji,
  daysLeft,
  isSerious,
  timeAgo,
  type TrailCondition,
  type TrailConditionType,
} from '@/features/conditions/conditionText';
import { conditions, useConditions } from '@/features/conditions/store';
import { ApiError } from '@/lib/api';
import { t, useLanguage } from '@/lib/i18n';
import { openProfile } from '@/lib/navigation';
import { colors, themed, useThemeScheme } from '@/lib/theme';

const MAX_NOTE = 300; // sunucudaki sınırla aynı

/**
 * Yol durumu: rotanın şu anki uyarıları ("yol kapalı", "çamurlu") ve yeni bildirim formu.
 * Haritadaki rota kartından açılır. Uyarılar türüne göre birkaç gün ya da hafta sonra kendiliğinden kalkar.
 */
export default function ConditionsScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const { trailId, title } = useLocalSearchParams<{ trailId: string; title?: string }>();
  const state = useConditions(trailId);
  const session = useAuth();
  const now = state?.status === 'done' ? state.loadedAt : 0;

  function confirmDelete(condition: TrailCondition) {
    Alert.alert(t.conditions.deleteTitle, t.conditions.deleteBody, [
      { text: t.common.cancel, style: 'cancel' },
      {
        text: t.common.delete,
        style: 'destructive',
        onPress: () =>
          conditions
            .remove(trailId, condition.id)
            .catch((e) => Alert.alert(t.common.deleteFailed, e instanceof Error ? e.message : String(e))),
      },
    ]);
  }

  return (
    <KeyboardAvoidingView style={styles.container} behavior="padding">
      <ScrollView contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled">
        {title ? (
          <Text style={styles.trailTitle} numberOfLines={2}>
            {title}
          </Text>
        ) : null}

        <Text style={styles.sectionTitle}>{t.conditions.active}</Text>
        {state?.status === 'loading' && <ActivityIndicator color={colors.primary} />}
        {state?.status === 'error' && <Text style={styles.error}>{state.message}</Text>}
        {state?.status === 'done' && state.items.length === 0 && (
          <Text style={styles.muted}>{t.conditions.noneActive}</Text>
        )}
        {state?.status === 'done' &&
          state.items.map((c) => (
            <View key={c.id} style={[styles.item, isSerious(c.type) && styles.itemSerious]}>
              <Text style={[styles.itemTitle, isSerious(c.type) && styles.serious]}>
                {conditionEmoji(c.type)} {t.conditions.types[c.type]}
                {c.latitude != null ? ' 📍' : ''}
              </Text>
              {c.note ? <Text style={styles.text}>{c.note}</Text> : null}
              <View style={styles.itemFooter}>
                <Pressable onPress={() => openProfile(c.userName)} hitSlop={6} style={styles.flex}>
                  <Text style={styles.muted}>
                    {t.conditions.by(c.userName, timeAgo(c.createdAt, now, t.conditions))} ·{' '}
                    {t.conditions.expires(daysLeft(c.expiresAt, now))}
                  </Text>
                </Pressable>
                {c.canDelete && (
                  <Pressable onPress={() => confirmDelete(c)} hitSlop={8}>
                    <Text style={styles.resolve}>{t.conditions.resolve}</Text>
                  </Pressable>
                )}
              </View>
            </View>
          ))}

        <View style={styles.divider} />

        {session.status === 'signedIn' ? (
          <ReportForm trailId={trailId} />
        ) : (
          <View style={styles.signInRow}>
            <Text style={[styles.muted, styles.flex]}>{t.conditions.signInToReport}</Text>
            <Pressable onPress={() => router.push('/login')} style={styles.signIn}>
              <Text style={styles.signInText}>{t.common.signIn}</Text>
            </Pressable>
          </View>
        )}

        <Text style={styles.hint}>{t.conditions.explain}</Text>
      </ScrollView>
    </KeyboardAvoidingView>
  );
}

/** Tür seç, isteğe bağlı not yaz, istersen bulunduğun yeri ekle. */
function ReportForm({ trailId }: { trailId: string }) {
  const [type, setType] = useState<TrailConditionType | null>(null);
  const [note, setNote] = useState('');
  const [withLocation, setWithLocation] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const noteMissing = type === 'Other' && !note.trim();

  async function currentLocation() {
    const { status } = await Location.requestForegroundPermissionsAsync();
    if (status !== 'granted') throw new Error(t.conditions.locationDenied);
    const position = await Location.getCurrentPositionAsync({ accuracy: Location.Accuracy.High });
    return { latitude: position.coords.latitude, longitude: position.coords.longitude };
  }

  async function onSend() {
    if (!type) return;
    setBusy(true);
    setError(null);
    try {
      const location = withLocation ? await currentLocation() : null;
      const saved = await conditions.report(trailId, type, note, location);
      setType(null);
      setNote('');
      setWithLocation(false);
      Alert.alert(t.conditions.sentTitle, t.conditions.sentBody(daysLeft(saved.expiresAt, Date.now())));
    } catch (e) {
      const fields = e instanceof ApiError ? e.fields : {};
      setError(fields.location?.[0] ?? fields.note?.[0] ?? (e instanceof Error ? e.message : String(e)));
    } finally {
      setBusy(false);
    }
  }

  return (
    <View style={styles.form}>
      <Text style={styles.sectionTitle}>{t.conditions.reportTitle}</Text>
      <View style={styles.chips}>
        {CONDITION_TYPES.map(({ type: value, emoji }) => {
          const selected = value === type;
          return (
            <Pressable
              key={value}
              onPress={() => {
                setType(value);
                setError(null);
              }}
              style={[styles.chip, selected && styles.chipSelected]}
              accessibilityRole="radio"
              accessibilityState={{ selected }}
            >
              <Text style={[styles.chipText, selected && styles.chipTextSelected]}>
                {emoji} {t.conditions.types[value]}
              </Text>
            </Pressable>
          );
        })}
      </View>

      <TextInput
        style={styles.note}
        value={note}
        onChangeText={setNote}
        placeholder={t.conditions.notePlaceholder}
        placeholderTextColor={colors.muted}
        multiline
        maxLength={MAX_NOTE}
      />
      {noteMissing && <Text style={styles.muted}>{t.conditions.noteRequired}</Text>}

      <Pressable
        onPress={() => setWithLocation((v) => !v)}
        style={styles.checkRow}
        accessibilityRole="checkbox"
        accessibilityState={{ checked: withLocation }}
      >
        <View style={[styles.checkbox, withLocation && styles.checkboxOn]}>
          {withLocation && <Text style={styles.checkMark}>✓</Text>}
        </View>
        <View style={styles.flex}>
          <Text style={styles.text}>{t.conditions.markLocation}</Text>
          <Text style={styles.hint}>{t.conditions.locationHint}</Text>
        </View>
      </Pressable>

      <FormError message={error} />
      <PrimaryButton title={t.conditions.send} onPress={onSend} disabled={!type || noteMissing} busy={busy} />
    </View>
  );
}

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  content: { padding: 16, gap: 10, paddingBottom: 40 },
  flex: { flex: 1 },
  trailTitle: { fontSize: 20, fontWeight: '700', color: colors.text },
  sectionTitle: { fontSize: 17, fontWeight: '700', color: colors.text, marginTop: 6 },
  text: { fontSize: 15, color: colors.text },
  muted: { fontSize: 13, color: colors.muted },
  hint: { fontSize: 12, color: colors.muted },
  error: { fontSize: 14, color: colors.danger },
  serious: { color: colors.danger },
  item: {
    backgroundColor: colors.warningBackground,
    borderRadius: 12,
    padding: 12,
    gap: 4,
  },
  itemSerious: { backgroundColor: colors.dangerBackground },
  itemTitle: { fontSize: 16, fontWeight: '700', color: colors.warning },
  itemFooter: { flexDirection: 'row', alignItems: 'center', gap: 8, marginTop: 2 },
  resolve: { fontSize: 13, fontWeight: '700', color: colors.primaryDark },
  divider: { height: 1, backgroundColor: colors.border, marginVertical: 8 },
  signInRow: { flexDirection: 'row', alignItems: 'center', gap: 12 },
  signIn: { backgroundColor: colors.primary, borderRadius: 20, paddingHorizontal: 16, paddingVertical: 8 },
  signInText: { color: '#fff', fontSize: 15, fontWeight: '700' },
  form: { gap: 12 },
  chips: { flexDirection: 'row', flexWrap: 'wrap', gap: 8 },
  chip: {
    borderWidth: 1,
    borderColor: colors.border,
    backgroundColor: colors.card,
    borderRadius: 18,
    paddingHorizontal: 12,
    paddingVertical: 8,
  },
  chipSelected: { backgroundColor: colors.primary, borderColor: colors.primary },
  chipText: { fontSize: 14, color: colors.text },
  chipTextSelected: { color: colors.onPrimary, fontWeight: '700' },
  note: {
    minHeight: 80,
    borderWidth: 1,
    borderColor: colors.border,
    backgroundColor: colors.card,
    borderRadius: 10,
    padding: 12,
    fontSize: 15,
    color: colors.text,
    textAlignVertical: 'top',
  },
  checkRow: { flexDirection: 'row', alignItems: 'center', gap: 12 },
  checkbox: {
    width: 24,
    height: 24,
    borderRadius: 6,
    borderWidth: 2,
    borderColor: colors.border,
    alignItems: 'center',
    justifyContent: 'center',
  },
  checkboxOn: { backgroundColor: colors.primary, borderColor: colors.primary },
  checkMark: { color: colors.onPrimary, fontWeight: '800' },
}));
