#!/bin/sh
# Creates the Android upload key for Pugnora. Run it yourself, once: it asks you for a password that nobody else sees.
# The key and a small settings file land in ~/.pugnora (outside the repository). Back that folder up.
set -e
dir="$HOME/.pugnora"; ks="$dir/upload.keystore"; props="$dir/release.properties"
mkdir -p "$dir"; chmod 700 "$dir"
if [ -f "$ks" ]; then echo "$ks already exists. Not replacing it."; exit 1; fi
printf "Choose a password for the upload key (at least 6 characters): "; stty -echo; read -r pass; stty echo; echo
printf "Type it again: "; stty -echo; read -r again; stty echo; echo
[ "$pass" = "$again" ] || { echo "The two entries do not match. Nothing was created."; exit 1; }
[ ${#pass} -ge 6 ] || { echo "Too short. Nothing was created."; exit 1; }
PUGNORA_KEY_PASS="$pass" keytool -genkeypair -keystore "$ks" -storetype PKCS12 -alias pugnora-upload \
  -keyalg RSA -keysize 2048 -validity 10000 -dname "CN=Pugnora, O=Bonhomie LLC" \
  -storepass:env PUGNORA_KEY_PASS -keypass:env PUGNORA_KEY_PASS
umask 077
printf 'keystore=%s\nalias=pugnora-upload\npassword=%s\n' "$ks" "$pass" > "$props"
chmod 600 "$ks" "$props"
echo "Done. Upload key: $ks"
echo "The build reads $props; keep both files private and backed up."
