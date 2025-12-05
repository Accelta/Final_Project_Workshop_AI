// Simpan dengan nama: BehaviorTree.cs
using System;
using System.Collections.Generic;

public enum BTState
{
    Success,
    Failure,
    Running
}

public abstract class BTNode
{
    public abstract BTState Evaluate();
}

// Selector: Jalankan child sampai ada yang Success
public class SelectorNode : BTNode
{
    private List<BTNode> children = new List<BTNode>();

    public SelectorNode(params BTNode[] nodes)
    {
        children.AddRange(nodes);
    }

    public override BTState Evaluate()
    {
        foreach (var child in children)
        {
            var state = child.Evaluate();
            if (state == BTState.Success || state == BTState.Running)
            {
                return state;
            }
        }
        return BTState.Failure;
    }
}

// Sequence: Jalankan child semua harus Success
public class SequenceNode : BTNode
{
    private List<BTNode> children = new List<BTNode>();

    public SequenceNode(params BTNode[] nodes)
    {
        children.AddRange(nodes);
    }

    public override BTState Evaluate()
    {
        foreach (var child in children)
        {
            var state = child.Evaluate();
            if (state == BTState.Failure)
                return BTState.Failure;
            if (state == BTState.Running)
                return BTState.Running;
        }
        return BTState.Success;
    }
}

// Condition: Cek kondisi (True/False)
public class ConditionNode : BTNode
{
    private Func<bool> condition;

    public ConditionNode(Func<bool> condition)
    {
        this.condition = condition;
    }

    public override BTState Evaluate()
    {
        return condition() ? BTState.Success : BTState.Failure;
    }
}

// Action: Lakukan sesuatu
public class ActionNode : BTNode
{
    private Func<BTState> action;

    public ActionNode(Func<BTState> action)
    {
        this.action = action;
    }

    public override BTState Evaluate()
    {
        return action();
    }
}