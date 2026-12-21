import { router, useLocalSearchParams } from 'expo-router';
import { useEffect, useState } from 'react';
import {
  ActivityIndicator,
  KeyboardAvoidingView,
  Pressable,
  ScrollView,
  StyleSheet,
  Switch,
  Text,
  TextInput,
  View,
} from 'react-native';

import { api, ApiError, type Difficulty, type UpdateTrailRequest } from '@/lib/api';
import { DIFFICULTIES, difficultyColor, difficultyLabel } from '@/lib/difficulty';
import { t, useLanguage } from '@/lib/i18n';
import { colors, themed, useThemeScheme } from '@/lib/theme';

type Load = { status: 'loading' } | { status: 'error'; message: string } | { status: 'ready' };

/** Kendi rotasının adını, açıklamasını, zorluğunu ve gizliliğini değiştirme. Geçmiş ekranından açılır. */
export default function EditTrailScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const { id } = useLocalSearchParams<{ id: string }>();
  const [load, setLoad] = useState<Load>({ status: 'loading' });
  const [form, setForm] = useState<UpdateTrailRequest>({ title: '', description: null, difficulty: 'Easy', isPublic: true });
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});

  // Formu rotanın şu anki bilgileriyle doldur.
  useEffect(() => {
    let cancelled = false;
    api
      .getTrail(id)
      .then((trail) => {
        if (cancelled) return;
        setForm({ title: trail.title, description: trail.description, difficulty: trail.difficulty, isPublic: trail.isPublic });
        setLoad({ status: 'ready' });
      })
      .catch((e: Error) => !cancelled && setLoad({ status: 'error', message: e.message }));
    return () => {
      cancelled = true;
    };
  }, [id]);

  const set = <K extends keyof UpdateTrailRequest>(key: K, value: UpdateTrailRequest[K]) =>
    setForm((f) => ({ ...f, [key]: value }));

  async function onSave() {
    setSaving(true);
    setError(null);
    setFieldErrors({});
    try {
      await api.updateTrail(id, { ...form, description: form.description?.trim() || null });
      router.back(); // Geçmiş ekranı odağa gelince listeyi kendisi tazeler
    } catch (e) {
      if (e instanceof ApiError && Object.keys(e.fields).length > 0) setFieldErrors(e.fields);
      else setError(e instanceof Error ? e.message : String(e));
    } finally {
      setSaving(false);
    }
  }

  if (load.status === 'loading') return <ActivityIndicator style={styles.center} color={colors.primary} />;
  if (load.status === 'error') return <Text style={[styles.center, styles.error]}>{load.message}</Text>;

  return (
    <KeyboardAvoidingView style={styles.container} behavior="padding">
      <ScrollView contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled">
        <View style={styles.field}>
          <Text style={styles.label}>{t.editTrail.title}</Text>
          <TextInput
            style={[styles.input, fieldErrors.title && styles.inputError]}
            value={form.title}
            onChangeText={(v) => set('title', v)}
            maxLength={120}
            returnKeyType="next"
          />
          <Errors messages={fieldErrors.title} />
        </View>

        <View style={styles.field}>
          <Text style={styles.label}>{t.editTrail.description}</Text>
          <TextInput
            style={[styles.input, styles.multiline, fieldErrors.description && styles.inputError]}
            value={form.description ?? ''}
            onChangeText={(v) => set('description', v)}
            placeholder={t.editTrail.descriptionPlaceholder}
            placeholderTextColor={colors.muted}
            maxLength={2000}
            multiline
            textAlignVertical="top"
          />
          <Errors messages={fieldErrors.description} />
        </View>

        <View style={styles.field}>
          <Text style={styles.label}>{t.editTrail.difficulty}</Text>
          <View style={styles.chips}>
            {DIFFICULTIES.map((d: Difficulty) => {
              const active = form.difficulty === d;
              return (
                <Pressable
                  key={d}
                  onPress={() => set('difficulty', d)}
                  style={[styles.chip, active && { backgroundColor: difficultyColor[d], borderColor: difficultyColor[d] }]}
                  accessibilityRole="radio"
                  accessibilityState={{ selected: active }}
                >
                  <Text style={[styles.chipText, active && styles.chipTextActive]}>{difficultyLabel[d]}</Text>
                </Pressable>
              );
            })}
          </View>
          <Errors messages={fieldErrors.difficulty} />
        </View>

        <View style={[styles.field, styles.switchRow]}>
          <Text style={styles.label}>{form.isPublic ? t.common.public : t.common.onlyMe}</Text>
          <Switch
            value={form.isPublic}
            onValueChange={(v) => set('isPublic', v)}
            trackColor={{ true: colors.primary }}
          />
        </View>

        {error && <Text style={styles.error}>{error}</Text>}

        <Pressable
          style={[styles.button, (saving || !form.title.trim()) && styles.buttonDisabled]}
          onPress={onSave}
          disabled={saving || !form.title.trim()}
        >
          {saving ? <ActivityIndicator color="#fff" /> : <Text style={styles.buttonText}>{t.common.save}</Text>}
        </Pressable>
      </ScrollView>
    </KeyboardAvoidingView>
  );
}

function Errors({ messages }: { messages?: string[] }) {
  return messages?.map((m) => (
    <Text key={m} style={styles.error}>
      {m}
    </Text>
  ));
}

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  center: { marginTop: 48, textAlign: 'center', paddingHorizontal: 24 },
  content: { padding: 24, gap: 18 },
  field: { gap: 6 },
  label: { fontSize: 14, fontWeight: '600', color: colors.text },
  input: {
    borderWidth: 1,
    borderColor: colors.border,
    backgroundColor: colors.card,
    borderRadius: 10,
    paddingHorizontal: 12,
    paddingVertical: 12,
    fontSize: 16,
    color: colors.text,
  },
  multiline: { minHeight: 110 },
  inputError: { borderColor: colors.danger },
  error: { fontSize: 13, color: colors.danger },
  chips: { flexDirection: 'row', gap: 8 },
  chip: {
    flex: 1,
    alignItems: 'center',
    paddingVertical: 10,
    borderRadius: 20,
    borderWidth: 1,
    borderColor: colors.border,
    backgroundColor: colors.card,
  },
  chipText: { fontSize: 15, fontWeight: '600', color: colors.text },
  chipTextActive: { color: '#fff' },
  switchRow: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
  button: {
    height: 54,
    borderRadius: 27,
    backgroundColor: colors.primary,
    alignItems: 'center',
    justifyContent: 'center',
    marginTop: 8,
  },
  buttonDisabled: { opacity: 0.5 },
  buttonText: { color: '#fff', fontSize: 18, fontWeight: '700' },
}));
