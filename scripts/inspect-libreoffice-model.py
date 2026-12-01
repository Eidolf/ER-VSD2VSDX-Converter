"""Summarize a VSD in a live LibreOffice UNO model, before any ODG export."""
import collections
import json
import pathlib
import shutil
import socket
import subprocess
import sys
import tempfile
import time

import uno
from com.sun.star.beans import PropertyValue
from com.sun.star.connection import NoConnectException
from com.sun.star.lang import DisposedException


def prop(name, value):
    p = PropertyValue()
    p.Name = name
    p.Value = value
    return p


def inspect(desktop, path):
    print("Loading " + pathlib.Path(path).name, file=sys.stderr, flush=True)
    document = desktop.loadComponentFromURL(
        pathlib.Path(path).resolve().as_uri(), "_blank", 0,
        (prop("Hidden", True), prop("ReadOnly", True), prop("MacroExecutionMode", 0)),
    )
    if document is None:
        raise RuntimeError("LibreOffice did not open the document: " + path)
    try:
        counts = collections.Counter()
        properties = collections.Counter()
        layers = collections.Counter()
        glue_ids = collections.Counter()
        interop_keys = collections.Counter()
        candidate_properties = collections.Counter()

        def shapes(collection):
            for index in range(collection.getCount()):
                shape = collection.getByIndex(index)
                counts["shapes"] += 1
                counts["type:" + shape.getShapeType()] += 1
                info = shape.getPropertySetInfo()
                names = {p.Name for p in info.getProperties()}
                for name in names:
                    if any(term in name.lower() for term in ("master", "property", "userdefined", "userdata")):
                        candidate_properties[name] += 1
                for name in ("StartShape", "EndShape", "StartGluePointIndex",
                             "EndGluePointIndex", "LayerName", "Name", "InteropGrabBag"):
                    if name in names:
                        properties[name] += 1
                for name in ("StartShape", "EndShape"):
                    if name in names and shape.getPropertyValue(name) is not None:
                        counts[name + ":connected"] += 1
                if "LayerName" in names:
                    layers[str(shape.getPropertyValue("LayerName"))] += 1
                if "InteropGrabBag" in names:
                    for item in shape.getPropertyValue("InteropGrabBag"):
                        interop_keys[item.Name] += 1
                for name in ("UserDefinedAttributes", "ParaUserDefinedAttributes"):
                    if name in names:
                        attributes = shape.getPropertyValue(name)
                        if attributes is not None and attributes.hasElements():
                            counts[name + ":nonempty"] += 1
                if hasattr(shape, "getGluePoints"):
                    points = shape.getGluePoints()
                    if points is not None:
                        counts["shapes_with_glue_points_interface"] += 1
                        for point_id in points.getIdentifiers():
                            glue_ids[str(point_id)] += 1
                            point = points.getByIdentifier(point_id)
                            counts["user_defined_glue_points" if point.IsUserDefined else "default_glue_points"] += 1
                if hasattr(shape, "getString") and shape.getString():
                    counts["nonempty_shape_texts"] += 1
                if shape.getShapeType() == "com.sun.star.drawing.GroupShape":
                    shapes(shape)

        pages = document.getDrawPages()
        for index in range(pages.getCount()):
            shapes(pages.getByIndex(index))
        layer_manager = document.getLayerManager()
        result = {
            "pages": pages.getCount(),
            "declared_layers": list(layer_manager.getElementNames()),
            "layer_membership": dict(layers),
            "glue_point_ids": dict(glue_ids),
            "interop_grab_bag_keys": dict(interop_keys),
            "candidate_property_names": dict(candidate_properties),
            "counts": dict(counts),
            "selected_property_availability": dict(properties),
        }
        return result
    except Exception:
        import traceback
        traceback.print_exc()
        raise


def main():
    if len(sys.argv) < 3:
        raise SystemExit("Usage: python inspect-libreoffice-model.py soffice.exe file.vsd [file.vsd ...]")
    with tempfile.TemporaryDirectory(prefix="lo-uno-inspect-") as profile:
        with socket.socket() as sock:
            sock.bind(("127.0.0.1", 0))
            port = sock.getsockname()[1]
        command = [
            sys.argv[1], "-env:UserInstallation=" + pathlib.Path(profile).as_uri(),
            "--headless", "--norestore", "--nodefault", "--nofirststartwizard",
            "--accept=socket,host=127.0.0.1,port=%d;urp;StarOffice.ComponentContext" % port,
        ]
        process = subprocess.Popen(command)
        desktop = None
        try:
            local = uno.getComponentContext()
            resolver = local.ServiceManager.createInstanceWithContext(
                "com.sun.star.bridge.UnoUrlResolver", local)
            deadline = time.monotonic() + 30
            while True:
                try:
                    context = resolver.resolve(
                        "uno:socket,host=127.0.0.1,port=%d;urp;StarOffice.ComponentContext" % port)
                    break
                except NoConnectException:
                    if time.monotonic() >= deadline:
                        raise TimeoutError("UNO listener did not become ready")
                    time.sleep(0.25)
            desktop = context.ServiceManager.createInstanceWithContext(
                "com.sun.star.frame.Desktop", context)
            for index, path in enumerate(sys.argv[2:]):
                copy = pathlib.Path(profile) / ("input-%d.vsd" % index)
                shutil.copyfile(path, copy)
                print(json.dumps({"input": pathlib.Path(path).name, "model": inspect(desktop, copy)},
                                 ensure_ascii=False, indent=2))
        finally:
            if desktop is not None:
                try:
                    if not desktop.terminate():
                        raise RuntimeError("LibreOffice refused to terminate")
                except DisposedException:
                    print("UNO bridge already disposed", file=sys.stderr)
            try:
                process.wait(timeout=15)
            except subprocess.TimeoutExpired:
                process.kill()
                process.wait()
                raise RuntimeError("LibreOffice launcher did not exit in time")


if __name__ == "__main__":
    main()
