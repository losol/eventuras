import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

import { describe, expect, it } from 'vitest';

// @ts-expect-error plain JavaScript module
import { generate } from './generate.mjs';

const json = (schema: unknown) => ({ content: { 'application/json': { schema } } });
const spec = (operation: object, schemas: object = {}) => ({
  paths: { '/v3/events/{id}/payment-methods': { get: { responses: { 200: {} }, ...operation } } },
  components: { schemas },
});
const schema = (value: object) => generate({ paths: {}, components: { schemas: { Thing: value } } });
const query = (param: object) =>
  generate(spec({ parameters: [{ in: 'query', name: 'x', schema: { type: 'array', items: { type: 'string' } }, ...param }] }));

describe('generate', () => {
  it('accepts the default serialization when it is spelled out', () => {
    expect(query({ style: 'form', explode: true, allowReserved: false })).toContain('x?: Array<string>;');
  });

  it('matches the committed SDK', () => {
    const document = fileURLToPath(new URL('../../../apps/api/docs/eventuras_v3.json', import.meta.url));
    const committed = fileURLToPath(new URL('../src/generated/sdk.ts', import.meta.url));
    expect(generate(JSON.parse(readFileSync(document, 'utf8'))) === readFileSync(committed, 'utf8')).toBe(true);
  });

  it('names operations after method and path, and makes options required when a field is', () => {
    const path = { in: 'path', name: 'id', required: true, schema: { type: 'integer' } };
    expect(generate(spec({ parameters: [path] }))).toContain(
      'getV3EventsByIdPaymentMethods = (options: Options<GetV3EventsByIdPaymentMethodsData>)'
    );
    expect(generate(spec({}))).toContain('(options?: Options<');
  });

  it('separates success and error types', () => {
    const responses = { 200: json({ type: 'string' }), 400: json({ $ref: '#/components/schemas/Problem' }), 429: {} };
    expect(generate(spec({ responses }))).toContain("request<string, Problem | unknown>('GET'");
  });

  it('keeps null on properties but not in enums', () => {
    const enumeration = schema({ enum: ['DraftEvent', null] });
    expect(enumeration).toContain('DRAFT_EVENT: "DraftEvent",');
    expect(enumeration).not.toContain('null');
    expect(schema({ type: 'object', properties: { a: { type: ['null', 'string'] } } })).toContain('a?: null | string;');
  });

  it.each([
    ['schema keyword', () => schema({ allOf: [] }), /keyword "allOf" in Thing/],
    ['keyword next to an enum', () => schema({ enum: ['A'], allOf: [] }), /keyword "allOf" in Thing/],
    ['method', () => generate({ paths: { '/x': { head: {} } } }), /"head" in path \/x/],
    ['path-level field', () => generate({ paths: { '/x': { parameters: [] } } }), /"parameters" in path \/x/],
    ['type', () => schema({ type: 'file' }), /type "file" in Thing/],
    ['content type', () => generate(spec({ requestBody: { content: { 'multipart/form-data': {} } } })), /multipart/],
    ['operation field', () => generate(spec({ servers: [] })), /operation field "servers"/],
    ['response field', () => generate(spec({ responses: { 200: { $ref: '#/x' } } })), /response field "\$ref"/],
    ['parameter field', () => generate(spec({ parameters: [{ in: 'query', name: 'x', content: {} }] })), /field "content"/],
    ['array style', () => query({ style: 'spaceDelimited' }), /style "spaceDelimited" for parameter "x"/],
    ['array explode', () => query({ explode: false }), /explode "false" for parameter "x"/],
    ['reserved characters', () => query({ allowReserved: true }), /allowReserved "true" for parameter "x"/],
    ['object parameter', () => query({ schema: { type: 'object' } }), /schema for parameter "x"/],
    ['array in the path', () => query({ in: 'path' }), /schema for parameter "x"/],
    ['parameter location', () => generate(spec({ parameters: [{ in: 'cookie', name: 'x' }] })), /"cookie"/],
  ])('stops on an unknown %s', (_, run, message) => {
    expect(run).toThrow(message);
  });
});
