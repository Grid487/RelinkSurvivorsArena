#!/usr/bin/env python3
"""Generate and validate the files only Chaos++ Survivors uses: its quest and its effect variants. Python 3.10+.

Rows in files other mods also change (quest lists, tables, text, effect lists) are added at startup by Run/QuestPack.cs;
tools/check_mod_orders.py checks those.
"""

from __future__ import annotations

import argparse
from pathlib import Path
import struct
import subprocess

from mastery_effects import build_mastery_effects
from msgpack_lite import Map, Str, UInt, dumps, loads
from placement import (
    ALT_GOLEM_OFFSETS, BOSS_SIGNAL_HASHES, ENEMY_IDS, PC_GOLEMS_UUID, PC_LIGHTS_UUID,
    PC_TRIGGER_UUID, _iter_nodes, _node_parts, build_arena_placement,
)

PROJECT = Path(__file__).resolve().parents[1]
GAME = PROJECT.parents[2]
DATA_TOOL = GAME / "mods/GBFRDataTools.exe/net9.0/GBFRDataTools.exe"
SOURCE = PROJECT / ".cache/src"
OUTPUT = PROJECT / "build/GBFR/data"
BASE = "40a310"
STAGE_DONOR = "40a309"
QUEST = "40a332"
SERIAL = 818
SORT = 853
STAGE = "p701"
STAGE_NUMBER = 0x701
SUBPHASE = 939223336
ARRIVAL = (0.1798552, 0.0, -35.5369415)
FORMATION_CONTROLLER = 8552902594570001011
CENTER = (0.0, 0.0, 10.0)
CARRIER_CONTROLLERS = (PC_TRIGGER_UUID, PC_LIGHTS_UUID, PC_GOLEMS_UUID)
OBJECTIVE = "TXT_QT_SURVIVE_40A332"
PROGRESS = 18094900049703026664
GUID = 182334733
UNLOCK_QUEST = 0x40A305

P402_STAGE_ACTIONS = {
    ("NavMeshSwitchAction", "roomName_", "r400_LND00"),
    ("LayoutGroupSetVisible", "groupName_", "r402_SwitchOn"),
    ("LayoutGroupSetVisible", "groupName_", "breakable_000"),
    ("ChangeMapInstanceCollision", "label_", "GRP_r40f_SwitchOn"),
}
P402_ACTION_TYPES = {kind for kind, _, _ in P402_STAGE_ACTIONS}
BOSS_INTRO_NODE = 132648443
BOSS_INTRO_STRIP_GUIDS = {
    171090123,   # BossAppearAction (invisible Fool's Golem intro + Vs Fool's Golem telop)
    474795042,   # StopVoiceText on BossAppearAction node
    405133383,   # Unreferenced p402 SendSignal on BossAppearAction node
    244979596,   # Unreferenced p402 SendSignal on BossAppearAction node
    1446552303,  # CheckReceptionState(state_=15) boss-appear wait
    74337618,    # PreparedSubBossAppearEvent(9.5s) sub-boss appear wait
    1928806043,  # Unused PreparedSubBossAppearEvent condition
}
INTRO_PRE_NODE = 1250201494
INTRO_TIMER_NODE = 1676126566
INTRO_TARGET_NODE = 1678016982
INTRO_PLAYABLE_NODE = 750423465
AFTER_SCENE_STARTUP_GUID = 223880262


def require(ok, message):
    if not ok:
        raise ValueError(message)


def source(rel):
    path = SOURCE / rel
    data_i = GAME / "data.i"
    if path.exists() and data_i.is_file() and path.stat().st_mtime < data_i.stat().st_mtime:
        path.unlink()   # stale extraction from an older game build
    if not path.exists():
        SOURCE.mkdir(parents=True, exist_ok=True)
        tool = subprocess.run(
            [str(DATA_TOOL), "extract", "-i", str(GAME / "data.i"), "-o", str(SOURCE), "-f", rel],
            capture_output=True, text=True, check=False,
        )
        require(tool.returncode == 0 and path.is_file(), f"Extraction failed for {rel}: {tool.stdout} {tool.stderr}")
    return path.read_bytes()


def quest_path(quest, name):
    return f"quest/ex/{quest}/{name}.msg"


def fsm_path(quest):
    return f"system/fsm/quest/quest_{quest}_0_ex_fsm_ingame.msg"


def scene_path(stage, quest):
    return f"layout/{stage}/placement_multi_{quest}.scene.msg"


def load_doc(raw):
    doc = loads(raw)
    require(dumps(doc) == raw, "MessagePack source failed lossless round trip")
    return doc


def baseinfo():
    doc = load_doc(source(quest_path(BASE, "baseinfo")))
    donor = load_doc(source(quest_path(STAGE_DONOR, "baseinfo")))
    require([str(doc[k]) for k in ("category_", "subCategory_", "serialNumber_", "time_")]
            == ["4", "10", "784", "3600"], "Carrier quest identity changed")
    for key, value in {"serialNumber_": SERIAL, "sortNo_": SORT}.items():
        doc[key] = Str(str(value))
    doc["exPlacementFilesInfo_"]["suffix_"][0] = Str(QUEST)
    doc["targetList_"][0]["textLabel_"] = Str(OBJECTIVE)
    remove_carrier_rewards(doc)
    multi = doc["multi_"]
    for key in ("islandId_", "location_"):
        multi[key] = donor["multi_"][key]
    multi["targetDispInfo_"]["textHash_"] = Str(OBJECTIVE)
    multi["multiQuestType_"] = Str("4")
    multi["isQuestStartFromBossAppear_"] = Str("false")
    return dumps(doc)


def remove_carrier_rewards(doc):
    # Vanilla category-4 boss data (e.g. 4fe404) blanks these fixed slots.
    for key in doc["reward_"].keys():
        doc["reward_"][key] = Str("")
    for entry in doc["treasureData_"]:
        entry["data_"] = Str("")
    for entry in doc["subMissions_"]:
        for key in entry.keys():
            entry[key] = Str("")
    require([str(task["label_"]) for task in doc["targetList_"][:2]]
            == ["TXT_QT_DESTROY_EM", "TXT_QT_RETURN_TOWN"], "Unexpected carrier target layout")
    del doc["targetList_"][2:]
    doc["lotData_"] = Str("")
    doc["rewardRank_"] = Str("0")
    doc["multi_"]["overwriteDropReward_[0]"] = Str("0")


def section():
    doc = load_doc(source(quest_path(BASE, "sectionlist")))
    carrier = doc["SectionList"][0]["Section"]
    donor_raw = load_doc(source(quest_path(STAGE_DONOR, "sectionlist")))
    donor = donor_raw["SectionList"][0]["Section"]
    require(int(donor["phaseNo"]) == STAGE_NUMBER and int(donor["subPhaseHash"]) == SUBPHASE,
            "Forgotten Sky section identity changed")
    for key in ("phaseNo", "subPhaseHash", "uniqueIdHash", "npcUniqueIdHash", "controllers"):
        carrier[key] = donor[key]
    return dumps(doc), int(donor["uniqueIdHash"])


def _is_p402_stage_action(key, value):
    if not isinstance(value, Map):
        return False
    kind = str(key)
    return any(
        kind == expected_kind and str(value.get(field, "")) == expected_value
        for expected_kind, field, expected_value in P402_STAGE_ACTIONS
    )


def fsm(spawn_id):
    raw = source(fsm_path(BASE))
    old = b"\xa6index_\xcd" + struct.pack(">H", 784)
    new = b"\xa6index_\xcd" + struct.pack(">H", SERIAL)
    require(raw.count(old) == 40, "Unexpected number of authored FSM identity indices")
    doc = load_doc(raw.replace(old, new))
    # Strip p402-specific stage actions and the 40a310 Fool's Golem boss-intro cutscene
    # while preserving BeginSection -> StartTimer -> AddTargetTask -> CheckReceptionState(12)+IsPlayableCamera
    # -> PC_GOLEMS startup signals -> ClearWithDrop.
    kept_pairs = []
    removed_p402 = 0
    removed_intro = 0
    rewired_pre = False
    cleared_subboss_wait = False
    dropped_boss_trans = False
    fade_in_enabled = False
    for key, value in doc.pairs:
        kind = str(key)
        if _is_p402_stage_action(key, value):
            removed_p402 += 1
            continue
        if isinstance(value, Map) and "guid_" in value and int(value["guid_"]) in BOSS_INTRO_STRIP_GUIDS:
            removed_intro += 1
            continue
        if kind == "FSMNode" and isinstance(value, Map) and int(value["guid_"]) == BOSS_INTRO_NODE:
            continue
        if kind == "Transition" and isinstance(value, Map):
            src = int(value["toNodeGuid_"])
            dst = int(value["fromNodeGuid_"])
            if src == INTRO_PRE_NODE and dst == BOSS_INTRO_NODE:
                value["fromNodeGuid_"] = UInt(INTRO_TIMER_NODE, value["fromNodeGuid_"].width)
                rewired_pre = True
            elif src == BOSS_INTRO_NODE and dst == INTRO_TIMER_NODE:
                dropped_boss_trans = True
                continue
            elif src == INTRO_TIMER_NODE and dst == INTRO_TARGET_NODE:
                value["conditionGuids_"].clear()
                cleared_subboss_wait = True
        if kind == "AfterSceneStartup" and isinstance(value, Map) and int(value["guid_"]) == AFTER_SCENE_STARTUP_GUID:
            value["finishFadeIn_"] = True
            fade_in_enabled = True
        kept_pairs.append((key, value))
    require(removed_p402 == len(P402_STAGE_ACTIONS),
            f"Expected to strip {len(P402_STAGE_ACTIONS)} p402 FSM stage actions, stripped {removed_p402}")
    require(removed_intro == len(BOSS_INTRO_STRIP_GUIDS),
            f"Expected to strip {len(BOSS_INTRO_STRIP_GUIDS)} boss-intro FSM items, stripped {removed_intro}")
    require(rewired_pre and dropped_boss_trans and cleared_subboss_wait and fade_in_enabled,
            "Failed to short-circuit BossAppearAction startup transitions cleanly")
    doc.pairs = kept_pairs
    begin = doc["BeginSection"]
    donor = load_doc(source(fsm_path(STAGE_DONOR)))["BeginSection"]
    require(int(begin["guid_"]) == GUID and int(donor["uniqueIdHash_"]) == spawn_id,
            "Section identity inconsistent with the FSM")
    for field in ("phaseNo_", "subPhaseNo_", "uniqueIdHash_"):
        begin[field] = donor[field]
    # Keep only the quest-local battle controllers and the donor's enemy-free arrival formation.
    controllers = begin["controllers_"]
    del controllers["detail5"]
    for index, original in enumerate(("detail2", "detail3", "detail4"), 1):
        controllers[f"detail{index}"] = controllers[original]
    controllers["detail4"] = donor["controllers_"]["detail3"]
    controllers["count"] = UInt(4, controllers["count"].width)
    return dumps(doc)


def scene():
    raw = source(scene_path("p402", BASE))
    require(raw.count(BASE.upper().encode()) == 1, "Missing or ambiguous carrier scene name")
    doc = load_doc(raw.replace(BASE.upper().encode(), QUEST.upper().encode()))
    # Keep the minimal 2 donor clear-carrier golems (no expand_enemies duplication).
    packed = build_arena_placement(doc, {"start": ARRIVAL, "center": CENTER})
    donor = load_doc(source(scene_path(STAGE, STAGE_DONOR)))
    donor_children = scene_group(donor)["mpChild"]
    formation = next(node for node in donor_children if controller_id(node) == FORMATION_CONTROLLER)
    scene_group(packed)["mpChild"].append(formation)
    return dumps(packed)


def scene_group(doc):
    root = doc["SceneHierarchy"]["mRootSceneObject"]["RootSceneObject"]
    return _node_parts(root["mpChild"][0])[1]


def controller_id(node):
    kind, fields = _node_parts(node)
    if kind == "PlacementController":
        return int(fields["mUuid"][1])
    return None


def build():
    sec, spawn = section()
    result = {
        quest_path(QUEST, "baseinfo"): baseinfo(),
        quest_path(QUEST, "sectionlist"): sec,
        fsm_path(QUEST): fsm(spawn),
        scene_path(STAGE, QUEST): scene(),
    }
    return result


def validate(pack):
    docs = {rel: load_doc(data) for rel, data in pack.items() if rel.endswith(".msg")}
    base = docs[quest_path(QUEST, "baseinfo")]
    sec = docs[quest_path(QUEST, "sectionlist")]["SectionList"][0]["Section"]
    flow = docs[fsm_path(QUEST)]
    begin = flow["BeginSection"]
    require((int(base["serialNumber_"]), int(base["sortNo_"]), int(base["time_"])) == (SERIAL, SORT, 3600),
            "Quest identity/timer validation failed")
    require(len(base["occurrenceList_"]) == 1
            and int(base["occurrenceList_"][0]["type_"]) == 1
            and int(base["occurrenceList_"][0]["id_"]) == UNLOCK_QUEST
            and int(base["occurrenceList_"][0]["count_"]) == 0, "Chaos++ prerequisite changed")
    require(len(base["targetList_"]) == 2
            and base["targetList_"][0]["textLabel_"] == OBJECTIVE
            and base["targetList_"][1]["label_"] == "TXT_QT_RETURN_TOWN", "Quest target layout changed")
    require(not any(base["reward_"].values())
            and all(not any(entry.values()) for entry in base["treasureData_"])
            and all(not any(entry.values()) for entry in base["subMissions_"])
            and not base["lotData_"]
            and base["rewardRank_"] == "0"
            and not base["actionDropRewardList_"], "Quest still references native reward lots")
    multi = base["multi_"]
    require(multi["isIgnoreDropEnemyReward_"] == "true"
            and multi["isQuestStartFromBossAppear_"] == "false"
            and all(multi[f"overwriteDropReward_[{i}]"] == "0" for i in range(9)),
            "Quest still enables carrier drops or boss-appear intro")
    require(str(base["exPlacementFilesInfo_"]["suffix_"][0]) == QUEST and base["fsmDataList_"][0]["suffix_"] == "0",
            "Baseinfo link validation failed")
    require(int(sec["guid"]) == int(begin["guid_"]) == GUID
            and int(sec["phaseNo"]) == int(begin["phaseNo_"]) == STAGE_NUMBER
            and base["fsmDataList_"][0]["hash_"] == str(PROGRESS)
            and int(sec["uniqueIdHash"]) == int(begin["uniqueIdHash_"])
            and int(sec["subPhaseHash"]) == SUBPHASE, "Section cross-reference failed")
    tuples = [(v["category_"], v["subcategory_"], v["index_"], v["progressHash_"])
              for _, v in flow.pairs if isinstance(v, Map) and "index_" in v and "category_" in v]
    require(len(tuples) == 30 and set(tuples) == {(4, 10, SERIAL, PROGRESS)},
            f"FSM identity validation failed (got {len(tuples)} tuples)")
    require(not any(str(k) in P402_ACTION_TYPES for k, _ in flow.pairs),
            "FSM still contains p402-specific stage actions")
    require(not any(str(k) in ("BossAppearAction", "PreparedSubBossAppearEvent") for k, _ in flow.pairs),
            "FSM still contains BossAppearAction or PreparedSubBossAppearEvent")
    edges = {(int(v["toNodeGuid_"]), int(v["fromNodeGuid_"])) for k, v in flow.pairs if str(k) == "Transition"}
    require((INTRO_PRE_NODE, INTRO_TIMER_NODE) in edges
            and (INTRO_TIMER_NODE, INTRO_TARGET_NODE) in edges
            and (INTRO_TARGET_NODE, INTRO_PLAYABLE_NODE) in edges
            and all(BOSS_INTRO_NODE not in edge for edge in edges),
            "FSM startup intro bypass transition graph validation failed")
    require(any(str(k) == "AfterSceneStartup" and bool(v["finishFadeIn_"]) for k, v in flow.pairs),
            "FSM AfterSceneStartup missing finishFadeIn_=True")
    require(any(str(k) == "CheckReceptionState" and int(v["state_"]) == 12 for k, v in flow.pairs)
            and not any(str(k) == "CheckReceptionState" and int(v["state_"]) == 15 for k, v in flow.pairs)
            and any(str(k) == "IsPlayableCamera" for k, _ in flow.pairs),
            "FSM CheckReceptionState(12)/IsPlayableCamera validation failed")
    conditions = [int(v["signalField_"][3]["Element"]) for k, v in flow.pairs if k == "RecvSignal"]
    require(sorted(conditions) == sorted(BOSS_SIGNAL_HASHES) and "ClearWithDrop" in flow and "StartTimer" in flow,
            "Authored clear or timer validation failed")
    layout = docs[scene_path(STAGE, QUEST)]
    groups = scene_group(layout)["mpChild"]
    controls = begin["controllers_"]
    ctrl_ids = {int(controls[f"detail{i}"]["objectId_"]) for i in range(1, int(controls["count"]) + 1)}
    require(ctrl_ids == {controller_id(node) for node in groups} == {*CARRIER_CONTROLLERS, FORMATION_CONTROLLER}
            and int(sec["controllers"]["controller"]["objectId"]) == FORMATION_CONTROLLER, "Placement controller links failed")
    formation = next(node for node in groups if controller_id(node) == FORMATION_CONTROLLER)
    positions = [f for _, f in _iter_nodes(_node_parts(formation)[1]) if str(f.get("memberType_")) == "12"]
    require(len(positions) == 4
            and all(abs(float(a) - b) < 0.001 for a, b in zip(positions[0]["mLocalMatrix"][12:15], ARRIVAL)),
            "Forgotten Sky arrival formation validation failed")
    enemies = [f for _, f in _iter_nodes(scene_group(layout)) if str(f.get("memberType_")) == "1"]
    require(sorted(int(f["values_"][0]["Element"]) for f in enemies) == sorted(ENEMY_IDS),
            "Carrier count or model validation failed")
    golem_sets = [f for _, f in _iter_nodes(scene_group(layout))
                  if str(f.get("groupType_")) == "2" and str(f.get("memberType_")) == "0"]
    expected_carrier_pos = [
        (CENTER[0] + ox, CENTER[1] + oy, CENTER[2] + oz) for ox, oy, oz in ALT_GOLEM_OFFSETS
    ]
    require(len(golem_sets) == len(ENEMY_IDS) and all(
        all(abs(float(a) - b) < 0.001 for a, b in zip(node["mLocalMatrix"][12:15], expected))
        for node, expected in zip(golem_sets, expected_carrier_pos)
    ), "Carrier placement position validation failed")
    carrier = dumps(next(node for node in groups if controller_id(node) == PC_GOLEMS_UUID))
    require(all(struct.pack(">Q", signal) in carrier for signal in BOSS_SIGNAL_HASHES),
            "Placement lost the original boss-death signal emitters")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="verify the existing build against its inputs")
    args = parser.parse_args()
    pack = build()
    validate(pack)
    pack.update(build_mastery_effects(source))
    if args.check:
        actual = {file.relative_to(OUTPUT).as_posix(): file.read_bytes()
                  for file in OUTPUT.rglob("*") if file.is_file()}
        require(actual == pack, "Generated data differs from build/GBFR/data; run this again without --check")
    else:
        for file in [f for f in OUTPUT.rglob("*") if f.is_file() and f.relative_to(OUTPUT).as_posix() not in pack]:
            file.unlink()   # left over from an older generator
        for rel, payload in pack.items():
            path = OUTPUT / rel
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(payload)
    print(f"Validated {len(pack)} files for {QUEST}, {STAGE}, serial {SERIAL}.")


if __name__ == "__main__":
    main()
