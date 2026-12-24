"""Placement transforms adapted from the local Chaos++ Skyfarer Arena tools."""


from __future__ import annotations


from msgpack_lite import Array, Float, Int, Map, Str, UInt


ENEMY_IDS = (5377, 5392)


CLONE_DELTAS = ((-8.0, 0.0, 0.0), (0.0, 0.0, -8.0))


MASK64 = (1 << 64) - 1


MASK32 = (1 << 32) - 1


def _splitmix64(state: int) -> int:
    state = (state + 0x9E3779B97F4A7C15) & MASK64
    state = ((state ^ (state >> 30)) * 0xBF58476D1CE4E5B9) & MASK64
    state = ((state ^ (state >> 27)) * 0x94D049BB133111EB) & MASK64
    return (state ^ (state >> 31)) & MASK64


def _clone_value(value):
    """Deep copy keeping every wire width/family (copy.deepcopy loses them)."""
    if isinstance(value, Map):
        return Map([(key, _clone_value(item)) for key, item in value.pairs], width=value.width)
    if isinstance(value, Array):
        return Array([_clone_value(item) for item in value], width=value.width)
    if isinstance(value, Float):
        return Float(float(value), width=value.width)
    if isinstance(value, UInt):
        return UInt(int(value), width=value.width)
    if isinstance(value, Int):
        return Int(int(value), width=value.width)
    if isinstance(value, Str):
        return Str(str(value), family=value.family)
    return value


def _node_parts(node):
    """A scene object is a one-key map {ClassName: {fields}}."""
    if isinstance(node, Map) and len(node.pairs) == 1:
        cls, fields = node.pairs[0]
        if isinstance(fields, Map):
            return str(cls), fields
    return None, None


def _iter_nodes(root):
    """Yield (class, fields) for every scene node below root (depth-first)."""
    stack = [root]
    while stack:
        fields = stack.pop()
        kids = fields.get("mpChild")
        if not isinstance(kids, Array):
            continue
        for kid in kids:
            cls, child = _node_parts(kid)
            if child is None:
                continue
            yield cls, child
            stack.append(child)


def _uuid_sets(root):
    pairs, parts = set(), set()
    nodes = [root] + [fields for _, fields in _iter_nodes(root)]
    for fields in nodes:
        uuid = fields.get("mUuid")
        if isinstance(uuid, Array) and len(uuid) == 2:
            pair = (int(uuid[0]), int(uuid[1]))
            pairs.add(pair)
            parts.update(pair)
    return pairs, parts


def _fresh_uuid(fields, pairs, parts, seed):
    uuid = fields.get("mUuid")
    if not (isinstance(uuid, Array) and len(uuid) == 2):
        raise ValueError("node without an mUuid pair")
    state = (int(uuid[0]) ^ int(uuid[1]) ^ seed) & MASK64
    while True:
        high = _splitmix64(state)
        low = _splitmix64(state ^ 0xD1B54A32D192ED03)
        state = (state + 0x9E3779B97F4A7C15) & MASK64
        if high in parts or low in parts or (high, low) in pairs:
            continue
        pairs.add((high, low))
        parts.update((high, low))
        fields["mUuid"] = Array([UInt(high, uuid[0].width), UInt(low, uuid[1].width)],
                                width=uuid.width)
        return


def _fresh_name_hash(fields, taken, seed):
    name = fields.get("mName")
    if isinstance(name, Array) and len(name) == 2 and isinstance(name[1], int):
        state = seed
        while True:
            value = _splitmix64(state) & MASK32
            state = (state + 0x9E3779B97F4A7C15) & MASK64
            if value not in taken:
                taken.add(value)
                name[1] = UInt(value, name[1].width)
                return


def _offset(fields, dx, dz):
    matrix = fields.get("mLocalMatrix")
    if not isinstance(matrix, Array) or len(matrix) != 16:
        raise ValueError("node without a 16-float mLocalMatrix")
    for slot, delta in ((12, dx), (14, dz)):
        value = matrix[slot]
        matrix[slot] = Float(float(value) + delta, width=getattr(value, "width", 64) or 64)


def _set_translation(fields, x: float, y: float, z: float):
    matrix = fields.get("mLocalMatrix")
    if not isinstance(matrix, Array) or len(matrix) != 16:
        raise ValueError("node without a 16-float mLocalMatrix")
    for slot, coord in ((12, x), (13, y), (14, z)):
        value = matrix[slot]
        matrix[slot] = Float(float(coord), width=getattr(value, "width", 64) or 64)


PC_GOLEMS_UUID = 10092650890712894976


PC_TRIGGER_UUID = 3513124167085510145


PC_LIGHTS_UUID = 8644712394466756269


PC_INACTIVE_PROPS_UUID = 18288507975648008295


BOSS_SIGNAL_HASHES = (13759728189399929864, 15746989124546292871)


# Offsets relative to CENTER (0, 0, 10) placing the 2 minimal clear-carrier golems at
# (-24, 0, -26) and (24, 0, -26): safely on the p701 platform (~36.9m from center) and
# ~68 deg outside the player's +Z arrival sightline from (0.18, 0, -35.54).
ALT_GOLEM_OFFSETS = (
    (-24.0, 0.0, -36.0),
    (24.0, 0.0, -36.0),
)


def build_arena_placement(p402_doc, map_spec: dict):
    """Move the two minimal clear-carrier actors, trigger, and lights to Forgotten Sky."""
    doc = _clone_value(p402_doc)
    root = doc["SceneHierarchy"]["mRootSceneObject"]["RootSceneObject"]
    group = _node_parts(root["mpChild"][0])[1]
    sx, sy, sz = map_spec["start"]
    cx, cy, cz = map_spec["center"]

    kept_pcs = []
    for pc_wrap in group.get("mpChild", []):
        cls, pc = _node_parts(pc_wrap)
        if cls != "PlacementController" or pc is None:
            kept_pcs.append(pc_wrap)
            continue
        pc_lo = int(pc["mUuid"][1])
        if pc_lo == PC_INACTIVE_PROPS_UUID:
            continue  # drop p402 inactive prop controller
        if pc_lo == PC_GOLEMS_UUID:
            golem_idx = 0
            for child_wrap in pc.get("mpChild", []):
                _, ch = _node_parts(child_wrap)
                if ch is None:
                    continue
                if str(ch.get("groupType_")) == "2" and str(ch.get("memberType_")) == "0":
                    ox, oy, oz = ALT_GOLEM_OFFSETS[golem_idx % len(ALT_GOLEM_OFFSETS)]
                    golem_idx += 1
                    _set_translation(ch, cx + ox, cy + oy, cz + oz)
                    for sub_wrap in ch.get("mpChild", []):
                        _, sub = _node_parts(sub_wrap)
                        if sub is not None and str(sub.get("memberType_")) == "1":
                            _set_translation(sub, 0.0, 0.0, 0.0)
                elif str(ch.get("groupType_")) == "1" and str(ch.get("memberType_")) == "0":
                    _set_translation(ch, cx, cy, cz)
                    for sub_wrap in ch.get("mpChild", []):
                        _, sub = _node_parts(sub_wrap)
                        if sub is not None and str(sub.get("memberType_")) == "4":
                            _set_translation(sub, 0.0, 0.0, 0.0)
            if golem_idx != len(ENEMY_IDS):
                raise ValueError(f"Expected {len(ENEMY_IDS)} clear-carrier EnemySet groups, found {golem_idx}")
            kept_pcs.append(pc_wrap)
        elif pc_lo == PC_TRIGGER_UUID:
            # Keep controller + opDetails triggering PC_GOLEMS_UUID, strip p402 distant rocks
            for child_wrap in pc.get("mpChild", []):
                _, ch = _node_parts(child_wrap)
                if ch is not None and isinstance(ch.get("mpChild"), Array):
                    _set_translation(ch, cx, cy, cz)
                    ch["mpChild"] = Array([], width=ch["mpChild"].width)
            kept_pcs.append(pc_wrap)
        elif pc_lo == PC_LIGHTS_UUID:
            for child_wrap in pc.get("mpChild", []):
                _, ch = _node_parts(child_wrap)
                if ch is None:
                    continue
                _set_translation(ch, 0.0, 0.0, 0.0)
                for sub_wrap in ch.get("mpChild", []):
                    _, sub = _node_parts(sub_wrap)
                    if sub is None:
                        continue
                    nm = sub.get("mName")
                    label = str(nm[0]) if isinstance(nm, Array) and len(nm) > 0 else ""
                    if label in ("LightOnStart", "LightOnClear"):
                        _set_translation(sub, sx, sy, sz)
                    else:
                        _set_translation(sub, cx, cy, cz)
            kept_pcs.append(pc_wrap)
        else:
            kept_pcs.append(pc_wrap)

    group["mpChild"] = Array(kept_pcs, width=group["mpChild"].width)
    return doc


def expand_enemies(doc) -> dict:
    """Clone each EnemySet(groupType_2)+Enemy(memberType_1) pair once: 2 -> 4 foes.

    Clones keep values_ (enemy id, spawn-point link hash, unmapped columns) and
    points_ verbatim; only mUuid, the mName id and the group position change.
    The group's values_[0]/[3] hash links to a spawn-point member (memberType_4
    whose mUuid[1] equals it) - kept intact, so every foe keeps a valid spawn
    point.  Returns stats for the build log.
    """
    root = doc["SceneHierarchy"]["mRootSceneObject"]["RootSceneObject"]
    pairs, parts = _uuid_sets(root)
    name_hashes = set()
    for _, fields in _iter_nodes(root):
        name = fields.get("mName")
        if isinstance(name, Array) and len(name) == 2 and isinstance(name[1], int):
            name_hashes.add(int(name[1]))

    groups = []

    def find(fields):
        kids = fields.get("mpChild")
        if not isinstance(kids, Array):
            return
        for position, kid in enumerate(kids):
            cls, child = _node_parts(kid)
            if child is None:
                continue
            if (cls == "PlacementInfo" and str(child.get("groupType_")) == "2"
                    and str(child.get("memberType_")) == "0"):
                foes = [(i, c) for i, c in enumerate(child.get("mpChild", []))
                        if _node_parts(c)[0] == "PlacementInfo"
                        and str(_node_parts(c)[1].get("memberType_")) == "1"]
                if len(foes) != 1:
                    raise ValueError(f"EnemySet group holds {len(foes)} foes, want 1")
                groups.append((kids, position, kid, foes[0][0]))
            find(child)

    find(root)
    if len(groups) != len(ENEMY_IDS):
        raise ValueError(f"found {len(groups)} EnemySet groups, want {len(ENEMY_IDS)}")

    for index, (kids, position, kid, foe_position) in enumerate(groups):
        dx, _, dz = CLONE_DELTAS[index]
        clone = _clone_value(kid)
        _, clone_fields = _node_parts(clone)
        seed = (index + 1) * 0x9E3779B97F4A7C15
        _fresh_uuid(clone_fields, pairs, parts, seed)
        _fresh_name_hash(clone_fields, name_hashes, seed ^ 0x1234567)
        _offset(clone_fields, dx, dz)
        _, foe_fields = _node_parts(clone_fields["mpChild"][foe_position])
        _fresh_uuid(foe_fields, pairs, parts, seed ^ 0xABCDEF)
        _fresh_name_hash(foe_fields, name_hashes, seed ^ 0x7654321)
        kids.insert(position + 1, clone)

    foes = [f for _, f in _iter_nodes(root) if str(f.get("memberType_")) == "1"]
    return {"groups_before": len(groups), "groups_after": len(groups) * 2,
            "enemies_before": len(groups), "enemies_after": len(foes),
            "enemy_ids": sorted(int(f["values_"][0]["Element"]) for f in foes)}
