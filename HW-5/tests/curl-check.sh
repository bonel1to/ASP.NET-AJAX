#!/usr/bin/env bash
set -euo pipefail

base=${1:-http://127.0.0.1:5185}
base=${base%/}

request() {
    local expected=$1
    shift
    local -a request_args=("$@")

    printf '$ curl -sSi'
    while (( $# > 0 )); do
        printf ' \\\n  %q' "$1"
        case $1 in
            -X|-H|-d)
                printf ' %q' "$2"
                shift
                ;;
        esac
        shift
    done
    printf '\n'

    local raw status headers
    raw=$(curl -sSi -w $'\n%{http_code}' "${request_args[@]}")
    status=${raw##*$'\n'}
    raw=${raw%$'\n'*}
    headers=${raw%%$'\r\n\r\n'*}
    body=${raw#*$'\r\n\r\n'}
    etag=$(printf '%s\n' "$headers" | tr -d '\r' | awk 'tolower($1) == "etag:" {print $2}')

    printf '%s\n' "$headers" | tr -d '\r' | awk 'NR == 1 || tolower($1) ~ /^(etag|location|cache-control):$/'
    if [[ -n $body ]]; then
        jq . <<< "$body"
    fi
    printf '\n'

    if [[ $status != "$expected" ]]; then
        printf 'Expected HTTP %s, got %s\n' "$expected" "$status" >&2
        exit 1
    fi
}

echo '=== Conditional GET ==='
request 201 -X POST -H 'Content-Type: application/json' -d '{"title":"Write docs"}' "$base/todos"
created_etag=$etag
id=$(jq -er '.id' <<< "$body")
resource="$base/todos/$id"

request 200 "$resource"
first_etag=$etag
[[ -n $first_etag && $first_etag == "$created_etag" ]]

request 304 -H "If-None-Match: $first_etag" "$resource"
[[ -z $body && $etag == "$first_etag" ]]
echo 'OK: The unchanged task returned HTTP 304 with an empty body.'

printf '\n=== Conditional PUT ===\n'
request 428 -X PUT -H 'Content-Type: application/json' -d '{"title":"Missing tag"}' "$resource"

request 200 -X PUT -H 'Content-Type: application/json' -H "If-Match: $first_etag" \
    -d '{"title":"Write docs","completed":true}' "$resource"
new_etag=$etag
[[ -n $new_etag && $new_etag != "$first_etag" ]]
jq -e '.title == "Write docs" and .completed' <<< "$body" >/dev/null

request 412 -X PUT -H 'Content-Type: application/json' -H "If-Match: $first_etag" \
    -d '{"title":"Stale edit"}' "$resource"
[[ $etag == "$new_etag" ]]

request 200 -H "If-None-Match: $first_etag" "$resource"
[[ $etag == "$new_etag" ]]
jq -e '.title == "Write docs" and .completed' <<< "$body" >/dev/null
echo 'OK: The fresh edit changed the ETag. The stale edit did not overwrite it.'
