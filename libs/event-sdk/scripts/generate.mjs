/** Generates a typed function per API operation. Anything it does not know stops the build. */
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const METHODS = ['get', 'post', 'put', 'patch', 'delete'];
const PRIMITIVES = {
  string: 'string',
  integer: 'number',
  number: 'number',
  boolean: 'boolean',
  null: 'null',
};
const SUPPORTED = new Set(
  (
    '$ref type enum oneOf items properties required description format default deprecated pattern ' +
    'minLength maxLength minimum maximum minItems maxItems'
  ).split(' ')
);

const FIELDS = {
  document: ['openapi', 'info', 'paths', 'components', 'security', 'tags'],
  operation: [
    'tags',
    'summary',
    'description',
    'operationId',
    'parameters',
    'requestBody',
    'responses',
    'deprecated',
    'security',
  ],
  parameter: [
    'name',
    'in',
    'description',
    'required',
    'deprecated',
    'schema',
    'style',
    'explode',
    'allowReserved',
  ],
  body: ['description', 'required', 'content'],
  response: ['description', 'content', 'headers'],
};
const SHAPE_KEYWORDS = ['$ref', 'oneOf', 'enum', 'type', 'properties', 'items'];
const SHAPES = ['', '$ref', 'oneOf', 'enum', 'enum type', 'type', 'type properties', 'type items'];
/** How `src/client.ts` writes parameters, which is also the OpenAPI default. */
const SERIALIZATION = {
  path: { style: 'simple', explode: false, allowReserved: false },
  query: { style: 'form', explode: true, allowReserved: false },
  header: { style: 'simple', explode: false, allowReserved: false },
};

const checkFields = (kind, value, where) => {
  for (const field of Object.keys(value)) {
    if (!FIELDS[kind].includes(field))
      throw new Error(`Unsupported ${kind} field "${field}" in ${where}`);
  }
};

const pascal = value =>
  value
    .split(/[^a-zA-Z0-9]+/)
    .filter(Boolean)
    .map(word => word[0].toUpperCase() + word.slice(1))
    .join('');
const screamingSnake = value =>
  value.replace(/([a-z0-9])([A-Z])|([A-Z])([A-Z][a-z])/g, '$1$3_$2$4').toUpperCase();
const key = name => (/^[A-Za-z_$][\w$]*$/.test(name) ? name : JSON.stringify(name));
const refName = ref => pascal(ref.split('/').pop());
const union = types => [...new Set(types)].join(' | ') || 'unknown';
const comment = ({ description, deprecated }) => {
  const lines = [
    ...(description?.trim().split('\n') ?? []),
    ...(deprecated ? ['@deprecated'] : []),
  ];
  return lines.length
    ? `/**\n${lines.map(line => ` * ${line.replaceAll('*/', '*\\/')}`).join('\n')}\n */\n`
    : '';
};

const object = fields =>
  fields.length
    ? `{\n${fields.map(f => `${comment(f)}${key(f.name)}${f.required ? '' : '?'}: ${f.type};`).join('\n')}\n}`
    : '{}';

function toType(schema, where) {
  for (const keyword of Object.keys(schema)) {
    if (!SUPPORTED.has(keyword))
      throw new Error(`Unsupported schema keyword "${keyword}" in ${where}`);
  }
  const shape = SHAPE_KEYWORDS.filter(keyword => keyword in schema).join(' ');
  if (!SHAPES.includes(shape))
    throw new Error(`Unsupported schema combination "${shape}" in ${where}`);
  if (schema.$ref) return refName(schema.$ref);
  if (schema.oneOf) return union(schema.oneOf.map(option => toType(option, where)));
  if (schema.enum) {
    if (schema.enum.some(v => v !== null && typeof v !== 'string'))
      throw new Error(`Unsupported enum value in ${where}`);
    return union(schema.enum.map(v => JSON.stringify(v)));
  }
  return union(
    [schema.type ?? 'unknown'].flat().map(type => {
      if (type === 'unknown') return 'unknown';
      if (type === 'array') return `Array<${toType(schema.items, where)}>`;
      if (type === 'object') {
        if (!schema.properties) return '{ [key: string]: unknown }';
        return object(
          Object.entries(schema.properties).map(([name, property]) => ({
            ...property,
            name,
            required: schema.required?.includes(name),
            type: toType(property, `${where}.${name}`),
          }))
        );
      }
      if (!PRIMITIVES[type]) throw new Error(`Unsupported type "${type}" in ${where}`);
      return PRIMITIVES[type];
    })
  );
}

function toSchema([id, schema]) {
  const name = pascal(id);
  const type = toType(schema, id);
  if (!schema.enum) return `${comment(schema)}export type ${name} = ${type};`;
  // .NET lists null in enums that are nullable somewhere; nullability belongs to the property.
  const members = schema.enum
    .filter(v => v !== null)
    .map(v => `${key(screamingSnake(v))}: ${JSON.stringify(v)},`);
  return `${comment(schema)}export const ${name} = {\n${members.join('\n')}\n} as const;\nexport type ${name} = (typeof ${name})[keyof typeof ${name}];`;
}

const content = (kind, part, where) => {
  checkFields(kind, part, where);
  const types = Object.keys(part.content ?? {});
  if (!types.length) return 'unknown';
  // The client sends application/json, and reads any JSON type.
  const json = types.filter(type => type === 'application/json' || type.endsWith('+json'));
  if (!json.length || (kind === 'body' && !json.includes('application/json'))) {
    throw new Error(`Unsupported content type "${types.join(', ')}" in ${where}`);
  }
  const [type, ...others] = new Set(
    json.map(name => toType(part.content[name].schema ?? {}, where))
  );
  if (others.length) throw new Error(`Different schemas per content type in ${where}`);
  return type;
};

/** `PUT /v3/events/{id}` → `putV3EventsById`. */
const operationName = (method, path) =>
  method +
  path
    .split('/')
    .map(part => (part.startsWith('{') ? 'By' : '') + pascal(part))
    .join('');

const LOCATIONS = { path: 'path', query: 'query', header: 'headers' };

/** Whether the client can write a value of this schema as text in a URL or header. */
function isText(schema, schemas) {
  if (schema?.$ref) return isText(schemas[schema.$ref.split('/').pop()], schemas);
  if (schema?.oneOf) return schema.oneOf.every(option => isText(option, schemas));
  if (schema?.enum) return true;
  return Boolean(schema?.type) && [schema.type].flat().every(type => type in PRIMITIVES);
}

function checkPath(path, parameters, where) {
  const placeholders = [...path.matchAll(/\{([^{}]*)\}/g)].map(match => match[1]);
  const declared = parameters
    .filter(param => param.in === 'path' && param.required)
    .map(param => param.name);
  const all = parameters.filter(param => param.in === 'path');
  const valid = placeholders.every(name => /^\w+$/.test(name) && declared.includes(name));
  if (!valid || all.length !== placeholders.length) {
    throw new Error(`Path parameters do not match "${path}" in ${where}`);
  }
}

function checkParameter(param, schemas, where) {
  checkFields('parameter', param, where);
  const defaults = SERIALIZATION[param.in];
  if (!defaults) throw new Error(`Unsupported parameter in "${param.in}" in ${where}`);
  for (const [setting, value] of Object.entries(defaults)) {
    if ((param[setting] ?? value) !== value) {
      throw new Error(
        `Unsupported ${setting} "${param[setting]}" for parameter "${param.name}" in ${where}`
      );
    }
  }
  const { schema } = param;
  const isList = param.in === 'query' && [schema?.type].flat().includes('array');
  if (!isText(isList ? schema.items : schema, schemas)) {
    throw new Error(`Unsupported schema for parameter "${param.name}" in ${where}`);
  }
}

function toOperation(method, path, operation, schemas) {
  const name = operationName(method, path);
  checkFields('operation', operation, name);
  const fields = [];
  const parameters = operation.parameters ?? [];
  checkPath(path, parameters, name);
  for (const param of parameters) checkParameter(param, schemas, name);
  for (const [location, field] of Object.entries(LOCATIONS)) {
    const params = parameters
      .filter(param => param.in === location)
      .map(param => ({ ...param, type: toType(param.schema, `${name}.${param.name}`) }));
    if (params.length) {
      fields.push({
        name: field,
        required: params.some(param => param.required),
        type: object(params),
      });
    }
  }
  const { requestBody: body } = operation;
  if (body)
    fields.push({ name: 'body', required: body.required, type: content('body', body, name) });

  const results = success =>
    union(
      Object.entries(operation.responses)
        .filter(([status]) => status.startsWith('2') === success)
        .map(([, response]) => content('response', response, name))
    );
  const data = `${pascal(name)}Data`;
  const optional = fields.some(field => field.required) ? '' : '?';
  const doc = comment({
    description: [operation.summary, operation.description].filter(Boolean).join('\n\n'),
    deprecated: operation.deprecated,
  });
  return `export type ${data} = ${object(fields)};

${doc}export const ${name} = (options${optional}: Options<${data}>) =>
  request<${results(true)}, ${results(false)}>('${method.toUpperCase()}', ${JSON.stringify(path)}, options);`;
}

export function generate(spec) {
  checkFields('document', spec, 'the API document');
  const schemas = spec.components?.schemas ?? {};
  const operations = Object.entries(spec.paths).flatMap(([path, item]) =>
    Object.entries(item).map(([method, operation]) => {
      if (!METHODS.includes(method))
        throw new Error(`Unsupported field "${method}" in path ${path}`);
      return toOperation(method, path, operation, schemas);
    })
  );
  return [
    "// Generated by scripts/generate.mjs from the API's OpenAPI document. Do not edit.",
    "import { type Options, request } from '../client.js';",
    ...Object.entries(schemas).map(toSchema),
    ...operations,
  ]
    .join('\n\n')
    .concat('\n');
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  // Resolved through the workspace package so `turbo prune` keeps the document in Docker builds.
  const spec = JSON.parse(
    readFileSync(fileURLToPath(import.meta.resolve('@eventuras/api/openapi')), 'utf8')
  );
  const outDir = new URL('../src/generated/', import.meta.url);
  mkdirSync(outDir, { recursive: true });
  writeFileSync(new URL('sdk.ts', outDir), generate(spec));
}
