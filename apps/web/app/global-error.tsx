'use client';
/** Last-resort boundary when the root layout itself fails. */
export default function GlobalError({ reset }: { error: Error; reset: () => void }) {
  return (
    <html lang="ar" dir="rtl"><body style={{ fontFamily: 'system-ui', textAlign: 'center', padding: 48 }}>
      <h2>تعذر تحميل الربيع</h2><p>حدث خطأ غير متوقع. حاول مرة أخرى.</p>
      <button onClick={reset} style={{ padding: '10px 24px', borderRadius: 10, border: 0, background: '#ff9854', fontWeight: 700 }}>إعادة المحاولة</button>
    </body></html>
  );
}
