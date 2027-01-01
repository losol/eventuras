import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

import { describe, expect, it } from 'vitest';

// @ts-expect-error plain JavaScript module
import { generate } from './generate.mjs';

const json = (schema: unknown) => ({ content: { 'application/json': { schema } } });
const id = { in: 'path', name: 'id', required: true, schema: { type: 'integer' } };
const spec = (operation: object, schemas: object = {}, path = '/v3/payment-methods') => ({
  paths: { [path]: { get: { responses: { 200: {} }, ...operation } } },
  components: { schemas },
});
const schema = (value: object) =>
  generate({ paths: {}, components: { schemas: { Thing: value } } });
const query = (param: object) =>
  generate(
    spec({
      parameters: [
        { in: 'query', name: 'x', schema: { type: 'array', items: { type: 'string' } }, ...param },
      ],
    })
  );

const param = (schema: object, schemas: object = {}) =>
  generate(spec({ parameters: [{ in: 'query', name: 'x', schema }] }, schemas));
const F = { F: { type: 'object', properties: {} }, A: { $ref: '#/components/schemas/F' } };
const ref = (name: string) => ({ $ref: `#/components/schemas/${name}` });

describe('generate', () => {
  it('accepts the default serialization when it is spelled out', () => {
    expect(query({ style: 'form', explode: true, allowReserved: false })).toContain(
      'x?: Array<string>;'
    );
  });

  it('matches the committed SDK', () => {
    const document = fileURLToPath(
      new URL('../../../apps/api/docs/eventuras_v3.json', import.meta.url)
    );
    const committed = fileURLToPath(new URL('../src/generated/sdk.ts', import.meta.url));
    expect(
      generate(JSON.parse(readFileSync(document, 'utf8'))) === readFileSync(committed, 'utf8')
    ).toBe(true);
  });

  it('names operations after method and path, and makes options required when a field is', () => {
    expect(generate(spec({ parameters: [id] }, {}, '/v3/events/{id}/payment-methods'))).toContain(
      'getV3EventsByIdPaymentMethods = (options: Options<GetV3EventsByIdPaymentMethodsData>)'
    );
    expect(generate(spec({}))).toContain('(options?: Options<');
  });

  it('escapes names from the document', () => {
    const name = "a'b\\\n";
    expect(schema({ type: 'object', properties: { [name]: { type: 'string' } } })).toContain(
      `${JSON.stringify(name)}?: string;`
    );
  });

  it('separates success and error types', () => {
    const responses = {
      200: json({ type: 'string' }),
      400: json({ $ref: '#/components/schemas/Problem' }),
      429: {},
    };
    expect(generate(spec({ responses }))).toContain("request<string, Problem | unknown>('GET'");
  });

  it('keeps null on properties but not in enums', () => {
    const enumeration = schema({ enum: ['DraftEvent', null] });
    expect(enumeration).toContain('DRAFT_EVENT: "DraftEvent",');
    expect(enumeration).not.toContain('null');
    expect(schema({ type: 'object', properties: { a: { type: ['null', 'string'] } } })).toContain(
      'a?: null | string;'
    );
    expect(schema({ type: 'object', properties: { a: { enum: ['B', null] } } })).toContain(
      'a?: "B" | null;'
    );
  });

  it.each([
    ['schema keyword', () => schema({ allOf: [] }), /keyword "allOf" in Thing/],
    [
      'keyword next to an enum',
      () => schema({ enum: ['A'], allOf: [] }),
      /keyword "allOf" in Thing/,
    ],
    ['method', () => generate({ paths: { '/x': { head: {} } } }), /"head" in path \/x/],
    [
      'path-level field',
      () => generate({ paths: { '/x': { parameters: [] } } }),
      /"parameters" in path \/x/,
    ],
    ['type', () => schema({ type: 'file' }), /type "file" in Thing/],
    [
      'content type',
      () => generate(spec({ requestBody: { content: { 'multipart/form-data': {} } } })),
      /multipart/,
    ],
    ['operation field', () => generate(spec({ servers: [] })), /operation field "servers"/],
    [
      'response field',
      () => generate(spec({ responses: { 200: { $ref: '#/x' } } })),
      /response field "\$ref"/,
    ],
    [
      'parameter field',
      () => generate(spec({ parameters: [{ in: 'query', name: 'x', content: {} }] })),
      /field "content"/,
    ],
    [
      'array style',
      () => query({ style: 'spaceDelimited' }),
      /style "spaceDelimited" for parameter "x"/,
    ],
    ['array explode', () => query({ explode: false }), /explode "false" for parameter "x"/],
    [
      'reserved characters',
      () => query({ allowReserved: true }),
      /allowReserved "true" for parameter "x"/,
    ],
    ['object parameter', () => query({ schema: { type: 'object' } }), /schema for parameter "x"/],
    ['array in a header', () => query({ in: 'header' }), /schema for parameter "x"/],
    [
      'nullable object parameter',
      () => param({ oneOf: [{ type: 'null' }, ref('F')] }, F),
      /schema for parameter "x"/,
    ],
    ['aliased object parameter', () => param(ref('A'), F), /schema for parameter "x"/],
    [
      'list of objects',
      () => param({ type: 'array', items: ref('F') }, F),
      /schema for parameter "x"/,
    ],
    [
      'list of lists',
      () => param({ type: 'array', items: { type: 'array' } }),
      /schema for parameter "x"/,
    ],
    ['untyped parameter', () => param({}), /schema for parameter "x"/],
    ['placeholder without a parameter', () => generate(spec({}, {}, '/x/{id}')), /Path parameters/],
    [
      'parameter without a placeholder',
      () => generate(spec({ parameters: [id] })),
      /Path parameters/,
    ],
    [
      'optional path parameter',
      () => generate(spec({ parameters: [{ ...id, required: false }] }, {}, '/x/{id}')),
      /Path parameters/,
    ],
    [
      'placeholder name',
      () => generate(spec({ parameters: [{ ...id, name: 'a-b' }] }, {}, '/x/{a-b}')),
      /Path parameters/,
    ],
    ['schema combination', () => schema({ properties: {} }), /combination "properties" in Thing/],
    ['enum value', () => schema({ enum: [1, 2] }), /enum value in Thing/],
    [
      'JSON body type',
      () => generate(spec({ requestBody: { content: { 'application/merge-patch+json': {} } } })),
      /merge-patch/,
    ],
    [
      'mix of response schemas',
      () =>
        generate(
          spec({
            responses: {
              200: {
                content: { 'application/json': {}, 'a/b+json': { schema: { type: 'string' } } },
              },
            },
          })
        ),
      /Different schemas/,
    ],
    ['document field', () => generate({ paths: {}, servers: [] }), /document field "servers"/],
    [
      'parameter location',
      () => generate(spec({ parameters: [{ in: 'cookie', name: 'x' }] })),
      /"cookie"/,
    ],
  ])('stops on an unknown %s', (_, run, message) => {
    expect(run).toThrow(message);
  });
});
