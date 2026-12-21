import { router, Stack, useLocalSearchParams } from 'expo-router';
import { useEffect, useState } from 'react';
import { ActivityIndicator, KeyboardAvoidingView, ScrollView, StyleSheet, Switch, Text, View } from 'react-native';

import { Field, FormError, PrimaryButton } from '@/components/FormField';
import { myLists } from '@/features/lists/store';
import { api, ApiError, type SaveTrailListRequest } from '@/lib/api';
import { t, useLanguage } from '@/lib/i18n';
import { colors, themed, useThemeScheme } from '@/lib/theme';

const MAX_TITLE = 80; // sunucudaki sınırlarla aynı
const MAX_DESCRIPTION = 500;

/**
 * Yeni liste ya da listeyi düzenle. id verilirse düzenler; trailId verilirse yeni listeyi oluşturup
 * o rotayı hemen ekler ("Listeye ekle" ekranından gelince).
 */
export default function EditListScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const { id, trailId } = useLocalSearchParams<{ id?: string; trailId?: string }>();
  const [form, setForm] = useState<SaveTrailListRequest>({ title: '', description: null, isPublic: true });
  const [loading, setLoading] = useState(!!id);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});

  useEffect(() => {
    if (!id) return;
    let cancelled = false;
    api
      .getList(id)
      .then(({ list }) => {
        if (cancelled) return;
        setForm({ title: list.title, description: list.description, isPublic: list.isPublic });
        setLoading(false);
      })
      .catch((e: Error) => {
        if (cancelled) return;
        setError(e.message);
        setLoading(false);
      });
    return () => {
      cancelled = true;
    };
  }, [id]);

  async function save() {
    setSaving(true);
    setError(null);
    setFieldErrors({});
    try {
      if (id) await api.updateList(id, form);
      else {
        const created = await api.createList(form);
        if (trailId) await api.addTrailToList(created.id, trailId);
      }
      void myLists.reload();
      router.back();
    } catch (e) {
      if (e instanceof ApiError && Object.keys(e.fields).length > 0) setFieldErrors(e.fields);
      else setError(e instanceof Error ? e.message : String(e));
    } finally {
      setSaving(false);
    }
  }

  return (
    <KeyboardAvoidingView style={styles.container} behavior="padding">
      <Stack.Screen options={{ title: id ? t.screens.editList : t.screens.newList }} />
      {loading ? (
        <ActivityIndicator color={colors.primary} style={styles.loading} />
      ) : (
        <ScrollView contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled">
          <Field
            label={t.lists.title}
            value={form.title}
            onChangeText={(title) => setForm((f) => ({ ...f, title }))}
            placeholder={t.lists.titlePlaceholder}
            maxLength={MAX_TITLE}
            autoCapitalize="sentences"
            autoFocus={!id}
            errors={fieldErrors.title}
          />
          <Field
            label={t.lists.description}
            value={form.description ?? ''}
            onChangeText={(text) => setForm((f) => ({ ...f, description: text || null }))}
            placeholder={t.lists.descriptionPlaceholder}
            maxLength={MAX_DESCRIPTION}
            autoCapitalize="sentences"
            autoCorrect
            multiline
            style={styles.multiline}
            errors={fieldErrors.description}
          />
          <View style={styles.switchRow}>
            <View style={styles.flex}>
              <Text style={styles.label}>{form.isPublic ? t.common.public : t.common.onlyMe}</Text>
              <Text style={styles.muted}>{form.isPublic ? t.lists.publicHint : t.lists.privateHint}</Text>
            </View>
            <Switch
              value={form.isPublic}
              onValueChange={(isPublic) => setForm((f) => ({ ...f, isPublic }))}
              trackColor={{ true: colors.primary }}
            />
          </View>
          <FormError message={error} />
          <PrimaryButton
            title={id ? t.common.save : t.lists.create}
            onPress={() => void save()}
            busy={saving}
            disabled={form.title.trim().length === 0}
          />
        </ScrollView>
      )}
    </KeyboardAvoidingView>
  );
}

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  content: { padding: 16, gap: 12 },
  loading: { marginTop: 32 },
  multiline: { minHeight: 90, textAlignVertical: 'top', paddingTop: 10 },
  switchRow: { flexDirection: 'row', alignItems: 'center', gap: 12 },
  flex: { flex: 1 },
  label: { fontSize: 15, fontWeight: '600', color: colors.text },
  muted: { fontSize: 13, color: colors.muted, marginTop: 2 },
}));
