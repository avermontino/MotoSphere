/** @type {import('tailwindcss').Config} */
export default {
  darkMode: 'class',
  content: ['./index.html', './src/**/*.{ts,tsx}'],
  theme: {
    extend: {
      fontFamily: {
        sans: ['"Segoe UI Variable Text"', '"Segoe UI"', 'Inter', 'system-ui', 'sans-serif'],
        display: ['"Segoe UI Variable Display"', '"Segoe UI"', 'Inter', 'system-ui', 'sans-serif'],
        mono: ['"Cascadia Code"', '"JetBrains Mono"', 'Consolas', 'monospace'],
      },
      colors: {
        surface: {
          light: '#F3F4F6',
          dark: '#141518',
        },
        card: {
          light: '#FFFFFF',
          dark: '#1C1E22',
        },
        accent: {
          DEFAULT: '#0067C0',
          hover: '#0056A3',
          dark: '#4CC2FF',
        },
      },
    },
  },
  plugins: [],
};
