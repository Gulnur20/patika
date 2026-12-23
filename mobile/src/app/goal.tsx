import { router } from 'expo-router';
import { useState } from 'react';
import { KeyboardAvoidingView, Pressable, ScrollView, StyleSheet, Text, TextInput, View } from 'react-native';

import { PrimaryButton } from '@/components/FormField';
import { useAuth } from '@/features/auth/store';
import { GOAL_PRESETS_KM, MAX_GOAL_KM, parseGoalKm } from '@/features/goals/goalProgress';
import { goals, useGoal } from '@/features/goals/store';
import { formatDecimal } from '@/lib/format';
import { t, useLanguage } from '@/lib/i18n';
import { colors, themed, useThemeScheme } from '@/lib/theme';

/** Aylık mesafe hedefi: hazır değerlerden biri ya da elle yazılan km. */
export default function GoalScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const session = useAuth();
  const accountId = session.status === 'signedIn' ? session.user.id : null;
  const current = useGoal(accountId);
  const currentKm = current ? current / 1000 : null;

  // Kayıtlı hedef hazır değerlerden biri değilse kutuda görünsün.
  const [custom, setCustom] = useState(() =>
    currentKm != null && !GOAL_PRESETS_KM.includes(currentKm) ? formatDecimal(currentKm) : '',
  );
  const [picked, setPicked] = useState<number | null>(() =>
    currentKm != null && GOAL_PRESETS_KM.includes(currentKm) ? currentKm : null,
  );
  const [error, setError] = useState<string | null>(null);

  async function save() {
    const km = custom.trim() ? parseGoalKm(custom) : picked;
    if (km == null || !accountId) {
      setError(t.goal.invalid(MAX_GOAL_KM));
      return;
    }
    await goals.set(accountId, km * 1000);
    router.back();
  }

  async function remove() {
    if (accountId) await goals.set(accountId, null);
    router.back();
  }

  return (
    <KeyboardAvoidingView style={styles.container} behavior="padding">
      <ScrollView contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled">
        <Text style={styles.question}>{t.goal.question}</Text>

        <View style={styles.presets}>
          {GOAL_PRESETS_KM.map((km) => {
            const selected = picked === km && !custom.trim();
            return (
              <Pressable
                key={km}
                onPress={() => {
                  setPicked(km);
                  setCustom('');
                  setError(null);
                }}
                style={[styles.preset, selected && styles.presetActive]}
                accessibilityRole="radio"
                accessibilityState={{ checked: selected }}
              >
                <Text style={[styles.presetText, selected && styles.presetTextActive]}>{km} km</Text>
              </Pressable>
            );
          })}
        </View>

        <View style={styles.customRow}>
          <Text style={styles.customLabel}>{t.goal.custom}</Text>
          <TextInput
            style={[styles.input, error && styles.inputError]}
            value={custom}
            onChangeText={(v) => {
              setCustom(v);
              setError(null);
            }}
            keyboardType="decimal-pad"
            placeholder="30"
            placeholderTextColor={colors.muted}
            maxLength={6}
            accessibilityLabel={t.goal.custom}
          />
          <Text style={styles.unit}>km</Text>
        </View>
        {error && <Text style={styles.error}>{error}</Text>}

        <Text style={styles.hint}>{t.goal.hint}</Text>

        <PrimaryButton title={t.goal.save} onPress={() => void save()} disabled={picked == null && !custom.trim()} />
        {current != null && (
          <Pressable onPress={() => void remove()} style={styles.remove} accessibilityRole="button">
            <Text style={styles.removeText}>{t.goal.remove}</Text>
          </Pressable>
        )}
      </ScrollView>
    </KeyboardAvoidingView>
  );
}

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  content: { padding: 20, gap: 18 },
  question: { fontSize: 18, fontWeight: '700', color: colors.text, lineHeight: 26 },
  presets: { flexDirection: 'row', gap: 10 },
  preset: {
    flex: 1,
    height: 48,
    borderRadius: 24,
    borderWidth: 1,
    borderColor: colors.border,
    backgroundColor: colors.card,
    alignItems: 'center',
    justifyContent: 'center',
  },
  presetActive: { backgroundColor: colors.primary, borderColor: colors.primary },
  presetText: { fontSize: 16, fontWeight: '600', color: colors.text },
  presetTextActive: { color: colors.onPrimary, fontWeight: '700' },
  customRow: { flexDirection: 'row', alignItems: 'center', gap: 10 },
  customLabel: { flex: 1, fontSize: 15, color: colors.text },
  input: {
    width: 90,
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: 10,
    paddingHorizontal: 12,
    paddingVertical: 8,
    fontSize: 16,
    color: colors.text,
    backgroundColor: colors.card,
    textAlign: 'right',
  },
  inputError: { borderColor: colors.danger },
  unit: { fontSize: 15, color: colors.muted },
  error: { fontSize: 13, color: colors.danger },
  hint: { fontSize: 13, color: colors.muted, lineHeight: 19 },
  remove: { alignSelf: 'center', padding: 8 },
  removeText: { fontSize: 15, fontWeight: '600', color: colors.danger },
}));
