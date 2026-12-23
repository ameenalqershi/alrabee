import type { NextConfig } from 'next';

// The browser talks only to this origin. /api/* is forwarded to the AlRabee API so that the
// __Host- session cookies, Origin checks and CSRF tokens stay same-origin, as the API requires.
const api = process.env.ALRABEE_API_ORIGIN ?? 'https://127.0.0.1:8443';

const securityHeaders = [
  { key: 'X-Content-Type-Options', value: 'nosniff' },
  { key: 'X-Frame-Options', value: 'DENY' },
  { key: 'Referrer-Policy', value: 'no-referrer' },
  { key: 'Permissions-Policy', value: 'camera=(), microphone=(), geolocation=()' },
];

const config: NextConfig = {
  reactStrictMode: true,
  poweredByHeader: false,
  async rewrites() {
    return [{ source: '/api/:path*', destination: `${api}/api/:path*` }];
  },
  async headers() {
    return [{ source: '/:path*', headers: securityHeaders }];
  },
};

export default config;
