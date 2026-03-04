set -euo pipefail
source .attrs.sh

out=${outputs[out]}

mkdir -p $out/include/$pname
rsync -a --include="*/" --include="*.h" --exclude="*" $src/ $out/include/$pname/