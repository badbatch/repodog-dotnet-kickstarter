#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
cd "$repo_root"

openapi_source="${1:-http://localhost:8080/openapi/v1.json}"
client_path="tests/Kickstarter.IntegrationTests/ApiClient/GeneratedApiClient.g.cs"
temp_dir="$(mktemp -d)"
trap 'rm -rf "$temp_dir"' EXIT

dotnet tool run nswag openapi2csclient \
    "/input:$openapi_source" \
    "/output:$temp_dir/GeneratedApiClient.g.cs" \
    /ClassName:KickstarterApiClient \
    /Namespace:Kickstarter.IntegrationTests.ApiClient \
    /OperationGenerationMode:SingleClientFromOperationId \
    /InjectHttpClient:true \
    /UseBaseUrl:false \
    /JsonLibrary:SystemTextJson \
    /GenerateNullableReferenceTypes:true \
    /GenerateOptionalPropertiesAsNullable:true

sed 's/[[:space:]]*$//' "$temp_dir/GeneratedApiClient.g.cs" > "$client_path"
