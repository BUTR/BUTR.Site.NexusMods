// Orval input transformer; runs on an in-memory copy of the spec, so the committed file and the C#
// NSwag client are untouched.
//
// .NET's OpenAPI 3.1 output types a nullable array query param as `type: ["null","array"]`. Orval's
// fetch client only emits repeated keys (?ids=a&ids=b) when `type` is exactly "array"; otherwise
// it comma-joins (?ids=a,b), which the backend's QueryStringValueProvider binds as one element.
// Nullability is irrelevant for a query collection: an absent param already binds as null.
const HTTP_METHODS = ['get', 'put', 'post', 'delete', 'options', 'head', 'patch', 'trace'];

module.exports = (spec) => {
  for (const pathItem of Object.values(spec.paths ?? {})) {
    for (const method of HTTP_METHODS) {
      const operation = pathItem[method];
      for (const parameter of operation?.parameters ?? []) {
        if (parameter.in !== 'query' || !parameter.schema) continue;
        const type = parameter.schema.type;
        const isArray = Array.isArray(type) ? type.includes('array') : type === 'array';
        if (!isArray) continue;
        parameter.schema.type = 'array';
        parameter.explode = true;
      }
    }
  }
  return spec;
};
