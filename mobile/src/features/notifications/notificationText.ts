// Bildirim kutusundaki satırlar: "ayse “Karia Yolu” rotana 4 yıldız verdi".
// Saf fonksiyon (uygulamanın geri kalanını import etmez): Node'un test aracıyla test ediliyor.

import type { TrailConditionType } from '../conditions/conditionText';

/** Sunucunun cevabı (GET /api/notifications). */
export type AppNotification = {
  id: string;
  type: 'Review' | 'Photo' | 'Condition';
  trailId: string;
  trailTitle: string;
  trailIsMine: boolean; // false: favori rotam
  actorUserName: string;
  rating: number | null;
  conditionType: TrailConditionType | null;
  count: number; // aynı kişinin art arda eklediği fotoğraflar
  createdAt: string;
  isRead: boolean;
};

export type NotificationStrings = {
  review: (actor: string, trail: string, rating: number) => string;
  photo: (actor: string, trail: string, count: number) => string;
  conditionOwn: (actor: string, trail: string, condition: string) => string;
  conditionFavorite: (actor: string, trail: string, condition: string) => string;
};

export function notificationEmoji(n: AppNotification) {
  return n.type === 'Review' ? '⭐' : n.type === 'Photo' ? '📷' : '⚠️';
}

/** conditionLabel: tür adını o dilde verir ("Yol kapalı"); dil dosyası dışarıdan gelsin diye parametre. */
export function notificationText(
  n: AppNotification,
  s: NotificationStrings,
  conditionLabel: (type: TrailConditionType) => string,
) {
  switch (n.type) {
    case 'Review':
      return s.review(n.actorUserName, n.trailTitle, n.rating ?? 0);
    case 'Photo':
      return s.photo(n.actorUserName, n.trailTitle, n.count);
    default: {
      const label = n.conditionType ? conditionLabel(n.conditionType) : '';
      return n.trailIsMine
        ? s.conditionOwn(n.actorUserName, n.trailTitle, label)
        : s.conditionFavorite(n.actorUserName, n.trailTitle, label);
    }
  }
}
