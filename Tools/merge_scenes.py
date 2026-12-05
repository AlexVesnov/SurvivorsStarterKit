# Объединяет две .tscn в одну: корень каждой становится дочерним узлом нового корня.
# Все ext_resource идут первыми, затем sub_resource (Godot требует такой порядок).
# Использование: merge_scenes.py <out.tscn> <root_name> <file_a.tscn> <file_b.tscn>
import re
import sys


def parse(path):
    text = open(path, encoding="utf-8").read()
    body_start = text.index("[node ")
    header, body = text[:body_start], text[body_start:]
    # ресурсные блоки: заголовок + строки свойств до следующего тега (построчно)
    exts, subs = [], []
    cur = None
    for line in header.splitlines():
        if line.startswith("[ext_resource") or line.startswith("[sub_resource"):
            cur = [line]
            (exts if line.startswith("[ext") else subs).append(cur)
        elif cur is not None and line.strip():
            cur.append(line)
    exts = [b[0] + "\n" + "\n".join(b[1:]) + "\n" for b in exts]
    subs = [b[0] + "\n" + "\n".join(b[1:]) + "\n" for b in subs]
    ids = set(re.findall(r'id="([^"]+)"', header))
    root_name = re.search(r'^\[node name="([^"]+)"', body, re.M).group(1)
    return exts, subs, body, ids, root_name


def nest_body(body, root):
    out = []
    for line in body.splitlines():
        m = re.match(r'^\[node (.*)\]$', line)
        if m:
            attrs = m.group(1)
            nm = re.search(r'name="([^"]+)"', attrs).group(1)
            pm = re.search(r'parent="([^"]+)"', attrs)
            if nm == root:
                if pm:
                    attrs = attrs.replace(f'parent="{pm.group(1)}"', 'parent="."')
                else:
                    attrs += ' parent="."'
            else:
                p = pm.group(1)
                newp = root if p == "." else f"{root}/{p}"
                attrs = attrs.replace(f'parent="{p}"', f'parent="{newp}"')
            line = f"[node {attrs}]"
        out.append(line)
    return "\n".join(out) + "\n"


def main():
    out_path, root_name, path_a, path_b = sys.argv[1:5]
    ea, sa, body_a, ids_a, root_a = parse(path_a)
    eb, sb, body_b, ids_b, root_b = parse(path_b)
    dup = ids_a & ids_b
    if dup:
        sys.exit(f"Коллизия id ресурсов: {dup}")

    with open(out_path, "w", encoding="utf-8") as f:
        f.write("[gd_scene format=4]\n\n")
        for b in ea + eb:
            f.write(b if b.endswith("\n") else b + "\n")
        f.write("\n")
        for b in sa + sb:
            f.write(b if b.endswith("\n") else b + "\n")
        f.write("\n")
        f.write(f'[node name="{root_name}" type="Node3D"]\n\n')
        f.write(nest_body(body_a, root_a))
        f.write("\n")
        f.write(nest_body(body_b, root_b))
    n = len(re.findall(r"^\[node ", open(out_path, encoding="utf-8").read(), re.M))
    print(f"merged -> {out_path} ({n} nodes: {root_a} + {root_b})")


if __name__ == "__main__":
    main()
