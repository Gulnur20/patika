import { router } from 'expo-router';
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

import { auth, useAuth } from '@/features/auth/store';
import { schedule } from '@/features/schedule/store';
import { ApiError } from '@/lib/api';
import { t, useLanguage } from '@/lib/i18n';
import { colors, themed, useThemeScheme } from '@/lib/theme';

/**
 * Hesabı ve bütün yürüyüşleri kalıcı olarak silme. Google Play, hesap açılabilen uygulamalarda
 * bunun uygulamanın içinden yapılabilmesini istiyor. Yanlışlıkla silinmesin diye şifre tekrar sorulur.
 */
export default function DeleteAccountScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const session = useAuth();
  const [password, setPassword] = useState('');
  const [deleting, setDeleting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (session.status !== 'signedIn') {
    return <Text style={[styles.content, styles.muted]}>{t.deleteAccount.mustSignIn}</Text>;
  }

  function confirm() {
    Alert.alert(t.deleteAccount.confirmTitle, t.deleteAccount.confirmBody, [
      { text: t.common.cancel, style: 'cancel' },
      { text: t.deleteAccount.confirmYes, style: 'destructive', onPress: () => void onDelete() },
    ]);
  }

  async function onDelete() {
    setDeleting(true);
    setError(null);
    try {
      const accountId = session.status === 'signedIn' ? session.user.id : null;
      await auth.deleteAccount(password);
      if (accountId) await schedule.clear(accountId).catch(() => {}); // kurulmuş hatırlatmalar da gitsin
      router.back();
      Alert.alert(t.deleteAccount.doneTitle, t.deleteAccount.doneBody);
    } catch (e) {
      setError(e instanceof ApiError ? (e.fields.password?.[0] ?? e.message) : String(e));
      setDeleting(false);
    }
  }

  return (
    <KeyboardAvoidingView style={styles.container} behavior="padding">
      <ScrollView contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled">
        <Text style={styles.title}>{t.deleteAccount.title}</Text>
        <View style={styles.warning}>
          <Text style={styles.text}>
            {t.deleteAccount.warningBefore}
            <Text style={styles.bold}>{session.user.userName}</Text>
            {t.deleteAccount.warningAccount}
            <Text style={styles.bold}>{t.deleteAccount.warningWalks}</Text>
            {t.deleteAccount.warningAfter}
          </Text>
          <Text style={styles.muted}>
            {t.deleteAccount.tip}
          </Text>
        </View>

        <View style={styles.field}>
          <Text style={styles.label}>{t.deleteAccount.confirmLabel}</Text>
          <TextInput
            style={[styles.input, error && styles.inputError]}
            value={password}
            onChangeText={(v) => {
              setPassword(v);
              setError(null);
            }}
            secureTextEntry
            autoCapitalize="none"
            autoComplete="current-password"
            returnKeyType="done"
            accessibilityLabel={t.auth.password}
          />
          {error && <Text style={styles.error}>{error}</Text>}
        </View>

        <Pressable
          style={[styles.button, (deleting || !password) && styles.buttonDisabled]}
          onPress={confirm}
          disabled={deleting || !password}
          accessibilityRole="button"
        >
          {deleting ? <ActivityIndicator color="#fff" /> : <Text style={styles.buttonText}>{t.deleteAccount.button}</Text>}
        </Pressable>
        <Pressable onPress={() => router.back()} style={styles.cancel} hitSlop={8}>
          <Text style={styles.cancelText}>{t.common.cancel}</Text>
        </Pressable>
      </ScrollView>
    </KeyboardAvoidingView>
  );
}

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  content: { padding: 24, gap: 18 },
  title: { fontSize: 22, fontWeight: '700', color: colors.text },
  warning: {
    gap: 10,
    padding: 16,
    borderRadius: 12,
    backgroundColor: colors.card,
    borderLeftWidth: 4,
    borderLeftColor: colors.danger,
  },
  text: { fontSize: 15, lineHeight: 22, color: colors.text },
  bold: { fontWeight: '700' },
  muted: { fontSize: 14, lineHeight: 20, color: colors.muted },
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
  inputError: { borderColor: colors.danger },
  error: { fontSize: 13, color: colors.danger },
  button: {
    height: 54,
    borderRadius: 27,
    backgroundColor: colors.danger,
    alignItems: 'center',
    justifyContent: 'center',
    marginTop: 8,
  },
  buttonDisabled: { opacity: 0.5 },
  buttonText: { color: '#fff', fontSize: 17, fontWeight: '700' },
  cancel: { alignSelf: 'center', padding: 8 },
  cancelText: { fontSize: 16, fontWeight: '600', color: colors.muted },
}));
