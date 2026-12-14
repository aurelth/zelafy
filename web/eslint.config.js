// @ts-check
const eslint = require('@eslint/js');
const { defineConfig } = require('eslint/config');
const tseslint = require('typescript-eslint');
const angular = require('angular-eslint');

module.exports = defineConfig([
  {
    files: ['**/*.ts'],
    extends: [
      eslint.configs.recommended,
      tseslint.configs.strictTypeChecked,
      tseslint.configs.stylisticTypeChecked,
      angular.configs.tsRecommended,
    ],
    languageOptions: {
      parserOptions: {
        projectService: true,
        tsconfigRootDir: __dirname,
      },
    },
    processor: angular.processInlineTemplates,
    rules: {
      '@angular-eslint/directive-selector': [
        'error',
        { type: 'attribute', prefix: 'zf', style: 'camelCase' },
      ],
      '@angular-eslint/component-selector': [
        'error',
        { type: 'element', prefix: 'zf', style: 'kebab-case' },
      ],
      '@angular-eslint/prefer-on-push-component-change-detection': 'error',
      '@typescript-eslint/no-explicit-any': 'error',
      // Componentes e serviços do Angular podem não ter membros: o decorador é o que importa.
      '@typescript-eslint/no-extraneous-class': ['error', { allowWithDecorator: true }],
      '@typescript-eslint/restrict-template-expressions': ['error', { allowNumber: true }],
      '@typescript-eslint/explicit-member-accessibility': ['error', { accessibility: 'no-public' }],
    },
  },
  {
    files: ['**/*.spec.ts'],
    rules: {
      // Os testes usam asserções e dublês que o modo estrito não gosta.
      '@typescript-eslint/no-non-null-assertion': 'off',
      '@typescript-eslint/no-unsafe-assignment': 'off',
      '@typescript-eslint/no-unsafe-member-access': 'off',
    },
  },
  {
    // Ajudantes de teste: o parâmetro de tipo só diz o que o seletor devolve, e a asserção é segura num teste.
    files: ['src/testing/**/*.ts'],
    rules: {
      '@typescript-eslint/no-non-null-assertion': 'off',
      '@typescript-eslint/no-unnecessary-type-parameters': 'off',
    },
  },
  {
    // Com relógio falso, rodar "todos" os temporizadores faz uma contagem de 15 minutos andar tique a tique,
    // com uma espera de verdade por tique: no Windows isso estoura o limite de 5 s do teste. Andar um tempo
    // certo (advanceTimersByTime) ou só deixar as promessas terminarem (advanceTimersByTimeAsync(0)).
    files: ['**/*.spec.ts', 'src/testing/**/*.ts'],
    rules: {
      'no-restricted-properties': [
        'error',
        {
          object: 'jest',
          property: 'runAllTimers',
          message: 'Use jest.advanceTimersByTime(ms): runAllTimers anda toda contagem até o fim.',
        },
        {
          object: 'jest',
          property: 'runAllTimersAsync',
          message:
            'Use jest.advanceTimersByTimeAsync(0) para deixar as promessas terminarem, ou advanceTimersByTimeAsync(ms): runAllTimersAsync anda toda contagem até o fim, com uma espera real por tique.',
        },
      ],
    },
  },
  {
    files: ['**/*.html'],
    extends: [angular.configs.templateRecommended, angular.configs.templateAccessibility],
    rules: {},
  },
  {
    // Arquivos de configuracao em JavaScript.
    files: ['**/*.js', '**/*.mjs'],
    extends: [tseslint.configs.disableTypeChecked],
    rules: { '@typescript-eslint/no-require-imports': 'off' },
  },
]);
