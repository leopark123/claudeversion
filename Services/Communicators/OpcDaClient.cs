using System;
using System.Collections.Generic;
using Opc;
using Opc.Da;

namespace OpcPlcConnector.Services.Communicators
{
    public class OpcDaClient
    {
        private Opc.Da.Server _server;

        public void Connect(string serverUrl)
        {
            URL url = new URL(serverUrl);
            _server = new Opc.Da.Server(new OpcCom.Factory(), url);
            _server.Connect();
        }

        public void Disconnect()
        {
            if (_server != null && _server.IsConnected)
            {
                _server.Disconnect();
                _server = null;
            }
        }

        public ItemValueResult[] Read(Item[] items)
        {
            if (_server == null) throw new InvalidOperationException("未连接");
            return _server.Read(items);
        }

        public IdentifiedResult[] Write(ItemValue[] values)
        {
            if (_server == null) throw new InvalidOperationException("未连接");
            return _server.Write(values);
        }

        public Subscription CreateSubscription(string name, Item[] items, int rate, DataChangedEventHandler callback)
        {
            if (_server == null) throw new InvalidOperationException("未连接");
            var state = new SubscriptionState { Name = name, UpdateRate = rate, Active = true };
            var sub = (Subscription)_server.CreateSubscription(state);
            sub.AddItems(items);
            sub.DataChanged += callback;
            return sub;
        }

        public BrowseElement[] Browse(string itemId, BrowseFilters filters)
        {
            if (_server == null) throw new InvalidOperationException("未连接");
            try
            {
                BrowsePosition pos;
                var elements = _server.Browse(new ItemIdentifier(itemId), filters, out pos);
                var list = new List<BrowseElement>(elements ?? new BrowseElement[0]);
                while (pos != null)
                {
                    var more = _server.BrowseNext(ref pos);
                    if (more != null) list.AddRange(more); else break;
                }
                return list.ToArray();
            }
            catch { return new BrowseElement[0]; }
        }
    }
}