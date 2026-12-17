"""Exact hidden-line projection (OpenCascade HLR) -> 2D polylines in a known view frame."""
import numpy as np
import cadquery as cq
from OCP.gp import gp_Ax2, gp_Pnt, gp_Dir
from OCP.HLRBRep import HLRBRep_Algo, HLRBRep_HLRToShape
from OCP.HLRAlgo import HLRAlgo_Projector
from OCP.BRepLib import BRepLib
from OCP.BRepAdaptor import BRepAdaptor_Curve
from OCP.GCPnts import GCPnts_QuasiUniformDeflection
from OCP.TopExp import TopExp_Explorer
from OCP.TopAbs import TopAbs_EDGE
from OCP.TopoDS import TopoDS

def _edges(shape):
    ex = TopExp_Explorer(shape, TopAbs_EDGE)
    while ex.More():
        yield TopoDS.Edge_s(ex.Current()); ex.Next()

def _poly(edge, defl=0.02):
    c = BRepAdaptor_Curve(edge)
    d = GCPnts_QuasiUniformDeflection(c, defl)
    if not d.IsDone() or d.NbPoints() < 2:
        p0, p1 = c.Value(c.FirstParameter()), c.Value(c.LastParameter())
        return np.array([[p0.X(), p0.Y()], [p1.X(), p1.Y()]])
    return np.array([[d.Value(i).X(), d.Value(i).Y()] for i in range(1, d.NbPoints() + 1)])

def project(shapes, view_dir, x_dir, hidden=False):
    """view_dir: direction from the object towards the viewer. x_dir: drawing +x. Returns (visible, hidden) polylines."""
    comp = cq.Compound.makeCompound(shapes)
    algo = HLRBRep_Algo(); algo.Add(comp.wrapped)
    algo.Projector(HLRAlgo_Projector(gp_Ax2(gp_Pnt(0, 0, 0), gp_Dir(*view_dir), gp_Dir(*x_dir))))
    algo.Update(); algo.Hide()
    h = HLRBRep_HLRToShape(algo)
    vis, hid = [], []
    for getter, out in ((h.VCompound, vis), (h.OutLineVCompound, vis), (h.Rg1LineVCompound, None),
                        (h.HCompound, hid if hidden else None), (h.OutLineHCompound, hid if hidden else None)):
        if out is None: continue
        s = getter()
        if s.IsNull(): continue
        BRepLib.BuildCurves3d_s(s, 1e-6)
        for e in _edges(s):
            out.append(_poly(e))
    return vis, hid


def project_poly(shapes, view_dir, x_dir, hidden=False, defl=0.04):
    """Polygonal HLR (fast and robust on lofted/B-spline surfaces). Same output as project()."""
    from OCP.HLRBRep import HLRBRep_PolyAlgo, HLRBRep_PolyHLRToShape
    from OCP.BRepMesh import BRepMesh_IncrementalMesh
    algo = HLRBRep_PolyAlgo()
    for s in shapes:
        BRepMesh_IncrementalMesh(s.wrapped, defl, False, 0.2, True)
        algo.Load(s.wrapped)
    algo.Projector(HLRAlgo_Projector(gp_Ax2(gp_Pnt(0, 0, 0), gp_Dir(*view_dir), gp_Dir(*x_dir))))
    algo.Update()
    h = HLRBRep_PolyHLRToShape(); h.Update(algo)
    vis = []
    for getter in (h.VCompound, h.OutLineVCompound):
        s = getter()
        if s.IsNull(): continue
        for e in _edges(s):
            vis.append(_poly(e))
    return vis, []
