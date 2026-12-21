import * as SecureStore from 'expo-secure-store';
import { useSyncExternalStore } from 'react';

import { api, ApiError, setAuthHandlers, type AuthResponse, type User } from '@/lib/api';

// Oturumun tek "doğru kaynağı". Token telefonun şifreli deposunda (Android Keystore) saklanır,
// AsyncStorage'da değil: başka uygulamalar veya yedekler onu düz metin olarak okuyamasın.

const STORAGE_KEY = 'patika.auth.v1';

type Session = { token: string; expiresAt: string; user: User };

export type AuthState =
  | { status: 'loading' } // depodan henüz okunmadı
  | { status: 'signedOut' }
  | ({ status: 'signedIn' } & Session);

let state: AuthState = { status: 'loading' };
let loaded: Promise<void> | null = null;
const listeners = new Set<() => void>();

function set(next: AuthState) {
  state = next;
  listeners.forEach((l) => l());
}

async function save(session: Session | null) {
  try {
    if (session) await SecureStore.setItemAsync(STORAGE_KEY, JSON.stringify(session));
    else await SecureStore.deleteItemAsync(STORAGE_KEY);
  } catch (e) {
    console.warn('Oturum saklanamadı', e);
  }
}

function isExpired(s: Session) {
  return Date.parse(s.expiresAt) <= Date.now();
}

async function load() {
  let session: Session | null = null;
  try {
    const raw = await SecureStore.getItemAsync(STORAGE_KEY);
    session = raw ? (JSON.parse(raw) as Session) : null;
  } catch (e) {
    console.warn('Oturum okunamadı', e);
  }

  if (!session || isExpired(session)) {
    if (session) await save(null);
    set({ status: 'signedOut' });
    return;
  }

  // İnternet olmasa da uygulama açılsın diye kayıtlı oturumla hemen "girişli" başlıyoruz,
  // sonra arkadan sunucuya "bu token hâlâ geçerli mi?" diye soruyoruz.
  set({ status: 'signedIn', ...session });
  try {
    const user = await api.me();
    if (state.status === 'signedIn') {
      const fresh = { ...session, user };
      set({ status: 'signedIn', ...fresh });
      await save(fresh);
    }
  } catch (e) {
    // 401 ise setAuthHandlers'daki onUnauthorized zaten çıkış yaptırdı. Ağ hatasında oturum kalır.
    if (!(e instanceof ApiError)) console.warn('Oturum doğrulanamadı', e);
  }
}

async function signIn(res: AuthResponse) {
  const session: Session = { token: res.accessToken, expiresAt: res.expiresAt, user: res.user };
  set({ status: 'signedIn', ...session });
  await save(session);
}

async function signOut() {
  set({ status: 'signedOut' });
  await save(null);
}

// api.ts her istekte token'ı buradan alır; token reddedilirse (süresi dolmuş/geçersiz) çıkış yapılır.
setAuthHandlers({
  getToken: () => (state.status === 'signedIn' ? state.token : null),
  // Sadece reddedilen token hâlâ kullandığımız token ise (bu arada yeniden giriş yapılmadıysa).
  onUnauthorized: (rejected) => {
    if (state.status === 'signedIn' && state.token === rejected) void signOut();
  },
});

export const auth = {
  ensureLoaded() {
    loaded ??= load();
    return loaded;
  },

  getState: () => state,

  subscribe(listener: () => void) {
    listeners.add(listener);
    return () => listeners.delete(listener);
  },

  async login(login: string, password: string) {
    await signIn(await api.login({ login, password }));
  },

  async register(userName: string, email: string, password: string) {
    await signIn(await api.register({ userName, email, password }));
  },

  signOut,

  /** Şifremi unuttum: e-postadaki kod ve yeni şifreyle giriş yapar. */
  async resetPassword(login: string, code: string, newPassword: string) {
    await signIn(await api.resetPassword({ login, code, newPassword }));
  },

  sendVerificationCode: () => api.sendVerificationCode(),

  /** Kod doğruysa oturumdaki kullanıcı "doğrulanmış" olarak güncellenir. */
  async confirmEmail(code: string) {
    const user = await api.confirmEmail(code);
    if (state.status === 'signedIn') {
      const { status: _status, ...session } = state;
      const fresh = { ...session, user };
      set({ status: 'signedIn', ...fresh });
      await save(fresh);
    }
  },

  /** Sunucuda hesap silinince telefondaki oturum da silinir. */
  async deleteAccount(password: string) {
    await api.deleteAccount(password);
    await signOut();
  },
};

/** React bileşenlerinde: const session = useAuth(); */
export function useAuth() {
  return useSyncExternalStore(auth.subscribe, auth.getState);
}
