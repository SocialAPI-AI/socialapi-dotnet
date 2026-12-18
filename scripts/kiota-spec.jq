# Adapts openapi.json to what Kiota can express. Generic: names no endpoint.
def ref($n): {"$ref": "#/components/schemas/\($n)"};
def json($s): {"application/json": {"schema": $s}};
def name: .value.content["application/json"].schema["$ref"] // "" | split("/") | last // "";
def ok: [.responses | to_entries[] | select(.key | test("^2")) | name | select(. != "")] | unique;
def result: (.operationId[0:1] | ascii_upcase) + .operationId[1:] + "Result";
def request: (.operationId[0:1] | ascii_upcase) + .operationId[1:] + "Request";
def ops: .paths[][] | objects | select(.responses);
def bad: (.key | test("^[45]")) and (name | . != "" and . != "ErrorResponse");

# Error.Message shows the API's message.
.components.schemas.ErrorBody.properties.message["x-ms-primary-error-message"] = true
# Several success bodies: one flat type with the fields of all of them.
| reduce ([ops | select(ok | length > 1) | {key: result, value: ok}][]) as $e (.; .components.schemas[$e.key] = {type: "object", properties: ([.components.schemas[$e.value[]].properties] | add)})
# A schema used for an error becomes an exception class: never share it with a success body.
| reduce ([ops | .responses | to_entries[] | select(bad) | name] | unique[]) as $n (.; .components.schemas[$n + "Error"] = .components.schemas[$n])
| (ops) |= ((ok | length > 1) as $many | result as $result | .responses |= (with_entries(
      if $many and (.key | test("^2")) and name != "" then .value.content = json(ref($result))
      elif bad then .value.content = json(ref(name + "Error"))
      elif (.key | test("^[45]")) and .value.content["application/octet-stream"] then .value.content = json(ref("ErrorResponse"))
      else . end)
    | .default //= {description: "Any other error", content: json(ref("ErrorResponse"))}))

# Inline JSON bodies get a name; Kiota would call them after the path (WithPost_PostRequestBody).
| reduce ([.paths[][] | objects | select(.requestBody.content["application/json"].schema.properties)
    | {key: request, value: .requestBody.content["application/json"].schema}][]) as $e (.; .components.schemas[$e.key] = $e.value)
| (.paths[][] | objects | select(.requestBody.content["application/json"].schema.properties)) |= (request as $r | .requestBody.content = json(ref($r)))

# The spec gives integers no size; these generators would pick 32 bits and overflow (used_bytes).
| walk(if type == "object" and .type == "integer" and (has("format") | not) then .format = "int64" else . end)
