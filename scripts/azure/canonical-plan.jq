# Terraform emits relevant_attributes in varying order. Preserve every entry
# and all other arrays, including action sequences and provider values.
del(.timestamp)
| if (.relevant_attributes | type) == "array" then
    .relevant_attributes |= sort_by([.resource, .attribute, .])
  else . end
