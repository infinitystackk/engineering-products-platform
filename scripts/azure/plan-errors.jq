fromjson?
| select(.type == "diagnostic" and .diagnostic.severity == "error")
| .diagnostic as $d
| ([ $d.summary, $d.detail ] | map(strings) | join(" ") | ascii_downcase) as $error
| (if $error | test("error acquiring the state lock|lease(already|id)|lease is already") then "state lock"
   elif $error | test("authorizationfailed|forbidden|access denied|status(code)?[ :=]+403") then "access denied"
   elif $error | test("authenticationfailed|unauthorized|aadsts|status(code)?[ :=]+401") then "authentication failed"
   elif $error | test("resourcenotfound|parentresourcenotfound|resourcegroupnotfound|not found|could not be found|status(code)?[ :=]+404") then "not found"
   elif $error | test("missing required argument|invalid value for input variable|no value for required variable") then "invalid or missing configuration"
   else "unclassified diagnostic" end) as $kind
| ($d.address | if type == "string" and test("^(data\\.)?(module\\.[a-z_]+\\.)?azurerm_[a-z_]+\\.[a-z_]+$") then . else null end) as $address
| ($d.range.filename | if type == "string" and test("^[a-z_]+\\.tf$") then . else null end) as $file
| "Terraform plan error: " + $kind
  + (if $address then " at " + $address else "" end)
  + (if $file then " (" + $file + ":" + ($d.range.start.line | if type == "number" then tostring else "?" end) + ")" else "" end)
