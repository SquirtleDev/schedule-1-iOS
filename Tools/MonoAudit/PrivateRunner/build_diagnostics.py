"""Summarize structured Unity build errors without forwarding game data."""
from collections import Counter
import json
import re

from resolver_diagnostics import ASSEMBLIES

WORDS = set("""
a access action added all already android api apple application argument artifact
asset assets assetbundle atlases audio available backend base binary build
building buildfailedexception built builtin bundle cannot cancellation check class
clip code command compile compiled compiler compiling compression configuration
configured contains content could create cross data database decoded declared
default define dependency dependencies dependencygraph depth directory disallowed
does duplicate editor empty engine error exception exceeded exclude executable
exists export extension failed failure file files find first font format framework
fragment generated generation getter graphics has identifier illegal image import
imported importer importing incompatible include included index input internal
invalid ios is issue library linker linking list load loaded loading location
manager material materials memory mesh metal method missing model module mono
multiple native need no not null number object objects offset only open operation
output package packages parameter path pipeline platform player plugin plugins
pointer postprocessing preprocess project property quality read reference referenced
references render renderer rendering required requirement resource resources result
return runtime scene scenes script scripts sdk selected serialize serialized
server shader shadercompiler shaders shadow signature size source stage stripping
subasset subshader support supported system target targets task texture textures
to type unable undefined unity unitylinker unknown unsupported use used validation
value variant version vertex was web windows with write xcode
argumentexception filenotfoundexception invalidoperationexception ioexception
notimplementedexception notsupportedexception nullreferenceexception platformnotsupportedexception
divisionbyzeroexception indexoutofrangeexception typeloadexception shadercompilerexception
il2cpp burst arm64 iphoneos on of in for from the this and an as by while
expected detected length greater smaller than minimum maximum actual range
tags state dependencies objects packing packed compressed non readable
""".split()) | {assembly.lower() for assembly in ASSEMBLIES}

PROBLEM = re.compile(
    r"error|fail|exception|missing|unsupported|must|invalid|unable|cannot|not found|incompatible",
    re.IGNORECASE,
)
QUOTED = re.compile(r'''"[^"\r\n]+"|'[^'\r\n]+'|`[^`\r\n]+`''')
TOKEN = re.compile(r"[\w./\\:$@-]+|\[detail\]")


def message_shape(line):
    line = QUOTED.sub(" [detail] ", line)
    shape = []
    for token in TOKEN.findall(line):
        word = token.lower().strip(".:")
        value = word if word in WORDS else "[detail]"
        if value != "[detail]" or not shape or shape[-1] != value:
            shape.append(value)
        if len(shape) == 28:
            break
    return " ".join(shape).strip()


def summarize_build_diagnostics(path):
    messages, kinds = Counter(), Counter()
    seen = set()
    if not path.is_file():
        return {"counts": {}, "normalizedMessages": []}
    with path.open() as stream:
        for raw in stream:
            try:
                record = json.loads(raw)
            except json.JSONDecodeError:
                continue
            kind = record.get("kind")
            if kind not in ("Error", "Exception", "Assert"):
                continue
            message = record.get("message") or ""
            if (kind, message) in seen:
                continue
            seen.add((kind, message))
            kinds[kind] += 1
            for line in message.splitlines()[:100]:
                if not PROBLEM.search(line):
                    continue
                shape = message_shape(line)
                if shape and shape != "[detail]":
                    messages[shape] += 1
    return {
        "counts": dict(kinds),
        "normalizedMessages": [
            {"message": message, "occurrences": count} for message, count in messages.most_common(24)
        ],
    }
