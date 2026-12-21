import { router } from 'expo-router';
import { useState } from 'react';
import {
  ActivityIndicator,
  KeyboardAvoidingView,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  TextInput,
  View,
  type TextInputProps,
} from 'react-native';

import { auth } from '@/features/auth/store';
import { ApiError } from '@/lib/api';
import { t, useLanguage } from '@/lib/i18n';
import { colors, themed, useThemeScheme } from '@/lib/theme';

type Mode = 'login' | 'register';

/** Giriş yap / Kayıt ol. Rota kaydederken ya da Geçmiş sekmesinden açılır. */
export default function LoginScreen() {
  useThemeScheme(); // tema değişince bu ekran yeniden çizilsin (bkz. lib/theme.ts)
  useLanguage(); // dil değişince de (bkz. lib/i18n.ts)
  const [mode, setMode] = useState<Mode>('login');
  const [userName, setUserName] = useState('');
  const [email, setEmail] = useState('');
  const [login, setLogin] = useState('');
  const [password, setPassword] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});

  const isRegister = mode === 'register';

  function switchMode() {
    setMode(isRegister ? 'login' : 'register');
    setError(null);
    setFieldErrors({});
  }

  async function onSubmit() {
    setBusy(true);
    setError(null);
    setFieldErrors({});
    try {
      if (isRegister) await auth.register(userName.trim(), email.trim(), password);
      else await auth.login(login.trim(), password);

      // Geldiğimiz ekrana dön (ör. "Kaydet"); doğrudan açıldıysa haritaya.
      if (router.canGoBack()) router.back();
      else router.replace('/');
    } catch (e) {
      if (e instanceof ApiError && Object.keys(e.fields).length > 0) setFieldErrors(e.fields);
      else setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  const canSubmit = password.length > 0 && (isRegister ? userName.trim() && email.trim() : login.trim());

  return (
    <KeyboardAvoidingView style={styles.container} behavior="padding">
      <ScrollView contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled">
        <Text style={styles.emoji}>🥾</Text>
        <Text style={styles.title}>{isRegister ? t.auth.joinTitle : t.auth.welcomeBack}</Text>
        <Text style={styles.subtitle}>
          {isRegister
            ? t.auth.joinText
            : t.auth.signInText}
        </Text>

        {isRegister ? (
          <>
            <Field
              label={t.auth.userName}
              value={userName}
              onChangeText={setUserName}
              errors={fieldErrors.userName}
              autoComplete="username-new"
              placeholder={t.auth.userNamePlaceholder}
            />
            <Field
              label={t.auth.email}
              value={email}
              onChangeText={setEmail}
              errors={fieldErrors.email}
              autoComplete="email"
              keyboardType="email-address"
              placeholder={t.auth.emailPlaceholder}
            />
          </>
        ) : (
          <Field
            label={t.auth.login}
            value={login}
            onChangeText={setLogin}
            errors={fieldErrors.login}
            autoComplete="username"
          />
        )}

        <Field
          label={t.auth.password}
          value={password}
          onChangeText={setPassword}
          errors={fieldErrors.password}
          secureTextEntry
          autoComplete={isRegister ? 'new-password' : 'current-password'}
          placeholder={isRegister ? t.auth.passwordPlaceholder : undefined}
          returnKeyType="done"
          onSubmitEditing={() => canSubmit && !busy && onSubmit()}
        />

        {error && <Text style={styles.error}>{error}</Text>}

        <Pressable
          onPress={onSubmit}
          disabled={!canSubmit || busy}
          style={({ pressed }) => [styles.button, { opacity: !canSubmit || busy ? 0.5 : pressed ? 0.85 : 1 }]}
        >
          {busy ? (
            <ActivityIndicator color="#fff" />
          ) : (
            <Text style={styles.buttonText}>{isRegister ? t.common.register : t.common.signIn}</Text>
          )}
        </Pressable>

        <Pressable onPress={switchMode} disabled={busy} style={styles.switch}>
          <Text style={styles.switchText}>
            {isRegister ? t.auth.haveAccount : t.auth.noAccount}
            <Text style={styles.link}>{isRegister ? t.common.signIn : t.common.register}</Text>
          </Text>
        </Pressable>
      </ScrollView>
    </KeyboardAvoidingView>
  );
}

function Field({ label, errors, ...input }: TextInputProps & { label: string; errors?: string[] }) {
  return (
    <View style={styles.field}>
      <Text style={styles.label}>{label}</Text>
      <TextInput
        style={[styles.input, errors && styles.inputError]}
        placeholderTextColor={colors.muted}
        autoCapitalize="none"
        autoCorrect={false}
        {...input}
      />
      {errors?.map((e) => (
        <Text key={e} style={styles.error}>
          {e}
        </Text>
      ))}
    </View>
  );
}

const styles = themed(() => StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  content: { padding: 24, gap: 14 },
  emoji: { fontSize: 48, textAlign: 'center', marginTop: 8 },
  title: { fontSize: 24, fontWeight: '700', color: colors.text, textAlign: 'center' },
  subtitle: { fontSize: 15, color: colors.muted, textAlign: 'center', marginBottom: 8 },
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
    backgroundColor: colors.primary,
    alignItems: 'center',
    justifyContent: 'center',
    marginTop: 8,
  },
  buttonText: { color: '#fff', fontSize: 18, fontWeight: '700' },
  switch: { alignItems: 'center', padding: 8 },
  switchText: { fontSize: 15, color: colors.muted },
  link: { color: colors.primary, fontWeight: '700' },
}));
