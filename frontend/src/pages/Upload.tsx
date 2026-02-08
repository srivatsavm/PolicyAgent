import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useDropzone } from 'react-dropzone';
import { useMutation } from '@tanstack/react-query';
import { documentsApi } from '../services/api';
import { Upload as UploadIcon, CheckCircle, AlertCircle, Loader } from 'lucide-react';
import type { UploadDocumentData } from '../types';
import './Upload.css';

const L400_CODES = ['L400-CI', 'L400-TPD', 'L400-IP', 'L400-TM', 'L400-WP', 'L400-DI'];
const CUSTOM_CODES = ['DRA', 'TRDA', 'TDRA', 'DWA', 'PWA', 'VCA', 'VCA+', 'VCE', 'IG', 'IGP'];
const FUND_NAMES = ['Equity Growth Fund', 'Balanced Portfolio Fund', 'Fixed Income Fund', 'Money Market Fund'];

export default function Upload() {
  const navigate = useNavigate();
  const [file, setFile] = useState<File | null>(null);
  const [error, setError] = useState<string>('');
  
  // Metadata fields
  const [title, setTitle] = useState('');
  const [contractName, setContractName] = useState('');
  const [description, setDescription] = useState('');
  const [lineOfBusiness, setLineOfBusiness] = useState('');
  const [policyReplacementDate, setPolicyReplacementDate] = useState('');
  const [selectedL400, setSelectedL400] = useState<string[]>([]);
  const [selectedCustom, setSelectedCustom] = useState<string[]>([]);
  const [selectedFunds, setSelectedFunds] = useState<string[]>([]);

  const uploadMutation = useMutation({
    mutationFn: (data: UploadDocumentData) => documentsApi.uploadDocument(data),
    onSuccess: (data) => {
      navigate(`/documents/${data.documentId}`);
    },
    onError: (error: any) => {
      setError(error.response?.data?.message || 'Failed to upload document');
    },
  });

  const { getRootProps, getInputProps, isDragActive } = useDropzone({
    accept: {
      'application/json': ['.json'],
    },
    maxFiles: 1,
    onDrop: (acceptedFiles) => {
      if (acceptedFiles.length > 0) {
        setFile(acceptedFiles[0]);
        setError('');
      }
    },
    onDropRejected: () => {
      setError('Please upload a valid JSON file');
    },
  });

  const toggleCode = (code: string, type: 'l400' | 'custom' | 'fund') => {
    if (type === 'l400') {
      setSelectedL400(prev => prev.includes(code) ? prev.filter(c => c !== code) : [...prev, code]);
    } else if (type === 'custom') {
      setSelectedCustom(prev => prev.includes(code) ? prev.filter(c => c !== code) : [...prev, code]);
    } else {
      setSelectedFunds(prev => prev.includes(code) ? prev.filter(c => c !== code) : [...prev, code]);
    }
  };

  const handleUpload = async () => {
    if (!file) return;
    const data: UploadDocumentData = {
      file,
      title: title || file.name,
      contractName: contractName || undefined,
      description: description || undefined,
      lineOfBusiness: lineOfBusiness || undefined,
      policyReplacementDate: policyReplacementDate || undefined,
      l400Codes: selectedL400.length > 0 ? selectedL400 : undefined,
      customCodes: selectedCustom.length > 0 ? selectedCustom : undefined,
      fundNames: selectedFunds.length > 0 ? selectedFunds : undefined,
    };
    uploadMutation.mutate(data);
  };

  const handleProcess = async () => {
    if (!file || !uploadMutation.data) return;
    try {
      await documentsApi.processDocument(uploadMutation.data.documentId);
      navigate(`/documents/${uploadMutation.data.documentId}`);
    } catch (err: any) {
      setError(err.response?.data?.message || 'Failed to start processing');
    }
  };

  return (
    <div className="upload-page">
      <div className="upload-header">
        <h1>Upload Document</h1>
        <p>Upload a policy document JSON file with metadata for processing</p>
      </div>

      <div className="upload-container">
        <div className="upload-card">
          <div {...getRootProps()} className={`dropzone ${isDragActive ? 'active' : ''}`}>
            <input {...getInputProps()} />
            <UploadIcon size={48} />
            {isDragActive ? (
              <p className="dropzone-text">Drop the file here...</p>
            ) : (
              <>
                <p className="dropzone-text">Drag & drop a JSON file here, or click to select</p>
                <p className="dropzone-hint">Only .json files are supported</p>
              </>
            )}
          </div>

          {file && (
            <div className="file-info">
              <CheckCircle size={20} className="file-icon" />
              <div className="file-details">
                <p className="file-name">{file.name}</p>
                <p className="file-size">{(file.size / 1024).toFixed(2)} KB</p>
              </div>
              <button className="remove-btn" onClick={() => setFile(null)}>Remove</button>
            </div>
          )}

          {/* Metadata Form */}
          <div className="metadata-form">
            <h2>Document Metadata</h2>
            
            <div className="form-row">
              <div className="form-group">
                <label>Title</label>
                <input type="text" placeholder="Policy document title" value={title}
                  onChange={e => setTitle(e.target.value)} className="form-input" />
              </div>
              <div className="form-group">
                <label>Contract Name</label>
                <input type="text" placeholder="e.g., AIA Benefits Policy v2.1" value={contractName}
                  onChange={e => setContractName(e.target.value)} className="form-input" />
              </div>
            </div>

            <div className="form-group">
              <label>Description</label>
              <textarea placeholder="Brief description of the policy document" value={description}
                onChange={e => setDescription(e.target.value)} className="form-textarea" />
            </div>

            <div className="form-row">
              <div className="form-group">
                <label>Line of Business</label>
                <select value={lineOfBusiness} onChange={e => {
                  setLineOfBusiness(e.target.value);
                  if (e.target.value !== 'Retail') { setSelectedL400([]); setSelectedCustom([]); }
                  if (e.target.value !== 'Group') { setSelectedFunds([]); }
                }} className="form-select">
                  <option value="">Select Line of Business</option>
                  <option value="Retail">Retail</option>
                  <option value="Group">Group</option>
                  <option value="Health">Health</option>
                </select>
              </div>
              <div className="form-group">
                <label>Policy Replacement Date</label>
                <input type="date" value={policyReplacementDate}
                  onChange={e => setPolicyReplacementDate(e.target.value)} className="form-input" />
              </div>
            </div>

            {/* L400 Codes - Retail Only */}
            {lineOfBusiness === 'Retail' && (
              <div className="form-group">
                <label>L400 Codes</label>
                <div className="code-grid">
                  {L400_CODES.map(code => (
                    <button key={code}
                      className={`code-chip ${selectedL400.includes(code) ? 'selected' : ''}`}
                      onClick={() => toggleCode(code, 'l400')}
                    >{code}</button>
                  ))}
                </div>
              </div>
            )}

            {/* Custom Codes - Retail Only */}
            {lineOfBusiness === 'Retail' && (
              <div className="form-group">
                <label>Custom Codes</label>
                <div className="code-grid">
                  {CUSTOM_CODES.map(code => (
                    <button key={code}
                      className={`code-chip ${selectedCustom.includes(code) ? 'selected' : ''}`}
                      onClick={() => toggleCode(code, 'custom')}
                    >{code}</button>
                  ))}
                </div>
              </div>
            )}

            {/* Fund Names - Group Only */}
            {lineOfBusiness === 'Group' && (
              <div className="form-group">
                <label>Fund Names</label>
                <div className="code-grid">
                  {FUND_NAMES.map(fund => (
                    <button key={fund}
                      className={`code-chip fund ${selectedFunds.includes(fund) ? 'selected' : ''}`}
                      onClick={() => toggleCode(fund, 'fund')}
                    >{fund}</button>
                  ))}
                </div>
              </div>
            )}
          </div>

          {error && (
            <div className="error-message">
              <AlertCircle size={20} />
              <span>{error}</span>
            </div>
          )}

          {uploadMutation.isSuccess && (
            <div className="success-message">
              <CheckCircle size={20} />
              <span>Document uploaded successfully!</span>
            </div>
          )}

          <div className="upload-actions">
            <button
              className="btn btn-primary"
              onClick={handleUpload}
              disabled={!file || uploadMutation.isPending || uploadMutation.isSuccess}
            >
              {uploadMutation.isPending ? (
                <><Loader size={20} className="spinner" /><span>Uploading...</span></>
              ) : uploadMutation.isSuccess ? (
                <><CheckCircle size={20} /><span>Uploaded</span></>
              ) : (
                <><UploadIcon size={20} /><span>Upload Document</span></>
              )}
            </button>

            {uploadMutation.isSuccess && (
              <button className="btn btn-secondary" onClick={handleProcess}>
                Start Processing
              </button>
            )}
          </div>
        </div>

        <div className="upload-instructions">
          <h2>Instructions</h2>
          <ol>
            <li>
              <strong>Prepare your document</strong>
              <p>Ensure your policy document is in valid JSON format matching the expected schema.</p>
            </li>
            <li>
              <strong>Fill in metadata</strong>
              <p>Add line of business, L400 codes, and other classification metadata.</p>
            </li>
            <li>
              <strong>Upload the file</strong>
              <p>Drag and drop your JSON file or click to browse and select it.</p>
            </li>
            <li>
              <strong>Process the document</strong>
              <p>After uploading, click "Start Processing" to extract and structure the content.</p>
            </li>
          </ol>
        </div>
      </div>
    </div>
  );
}
